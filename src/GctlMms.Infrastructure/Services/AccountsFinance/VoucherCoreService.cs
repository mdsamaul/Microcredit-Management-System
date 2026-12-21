using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class VoucherCoreService : IVoucherCoreService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public VoucherCoreService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    private static decimal R2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<VoucherValidationResult> ValidateVoucherRequestAsync(
        CreateVoucherRequest request,
        Guid? excludeVoucherId = null,
        CancellationToken ct = default)
    {
        if (!Enum.IsDefined(request.VoucherType))
            return new(false, 400, "Invalid voucher type.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (request.BranchId == Guid.Empty)
            return new(false, 400, "Branch is required.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (!CanAccessBranch(request.BranchId))
            return new(false, 403, "You are not authorized to access vouchers for another branch.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId, ct);
        if (branch is null || !branch.IsActive)
            return new(false, 400, "Selected branch was not found or is inactive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var narration = (request.Narration ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(narration) || narration.Length > 500)
            return new(false, 400, "Narration is required (max 500 characters).", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var referenceNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim();
        if (referenceNo is not null && referenceNo.Length > 64)
            return new(false, 400, "Reference number exceeds maximum length (64).", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (referenceNo is not null)
        {
            var dupRef = await _db.Vouchers.AsNoTracking()
                .AnyAsync(v => v.TenantId == _tenant.TenantId && v.ReferenceNo == referenceNo && (!excludeVoucherId.HasValue || v.Id != excludeVoucherId.Value), ct);
            if (dupRef)
                return new(false, 409, $"Duplicate reference number '{referenceNo}' is not allowed.", string.Empty, null, 0m, 0m, new List<VoucherLine>());
        }

        if (request.Lines is null || request.Lines.Count < 2)
            return new(false, 400, "Double-entry voucher requires at least 2 lines.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var normalizedLines = new List<VoucherLine>();
        foreach (var line in request.Lines)
        {
            if (line.Debit < 0m || line.Credit < 0m)
                return new(false, 400, "Voucher line amounts cannot be negative.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            var dr = R2(line.Debit);
            var cr = R2(line.Credit);
            if (dr == 0m && cr == 0m)
                continue;

            if (dr > 0m && cr > 0m)
                return new(false, 400, "A voucher line cannot have both Debit and Credit amounts.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            if (line.AccountId == Guid.Empty)
                return new(false, 400, "Every active voucher line must select a valid GL account.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            var memo = string.IsNullOrWhiteSpace(line.Memo) ? narration : line.Memo.Trim();
            if (memo.Length > 300)
                memo = memo[..300];

            normalizedLines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = line.AccountId,
                Debit = dr,
                Credit = cr,
                Memo = memo
            });
        }

        if (normalizedLines.Count < 2)
            return new(false, 400, "Double-entry voucher requires at least 2 non-zero lines.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var totalDr = R2(normalizedLines.Sum(l => l.Debit));
        var totalCr = R2(normalizedLines.Sum(l => l.Credit));
        if (totalDr <= 0m || totalDr != totalCr)
            return new(false, 400, $"Total Debit ({totalDr:N2}) must equal Total Credit ({totalCr:N2}) and be positive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var accountIds = normalizedLines.Select(l => l.AccountId).Distinct().ToList();
        var activeAccounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive && accountIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(ct);

        if (activeAccounts.Count != accountIds.Count)
            return new(false, 400, "One or more selected GL accounts were not found or are inactive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        return new(true, 200, null, narration, referenceNo, totalDr, totalCr, normalizedLines);
    }

    public async Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default)
    {
        var check = await ValidateVoucherRequestAsync(request, null, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var postDate = request.PostingDate.HasValue && request.PostingDate.Value != default
            ? request.PostingDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, request.BranchId, postDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var draftNo = await NextDraftVoucherNoAsync(request.VoucherType, ct, 0);
            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                VoucherNo = draftNo,
                VoucherType = request.VoucherType,
                PostingDate = postDate,
                Narration = check.Narration,
                ReferenceNo = check.ReferenceNo,
                TotalDebit = check.TotalDebit,
                TotalCredit = check.TotalCredit,
                Status = VoucherStatus.Draft,
                PostedBy = actor,
                Lines = check.Lines
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Accounts & Finance",
                Action = $"Saved Draft {request.VoucherType} Voucher",
                RefId = draftNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Draft {draftNo}: {check.TotalDebit:N2} — {check.Narration}"
            };

            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherDraftSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherDraftSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherDraftSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique draft voucher number. Please retry.", 409);
                    }
                    draftNo = await NextDraftVoucherNoAsync(request.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = draftNo;
                    audit.RefId = draftNo;
                    audit.Details = $"Draft {draftNo}: {check.TotalDebit:N2} — {check.Narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher save conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default)
    {
        var check = await ValidateVoucherRequestAsync(request, voucherId, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var voucher = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (voucher is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(voucher.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to edit vouchers in another branch.", 403);
            }

            if (voucher.Status != VoucherStatus.Draft)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Draft vouchers can be edited (current status: {voucher.Status}).", 400);
            }

            var hasBankSubledger = await _db.BankTransactions.AsNoTracking()
                .AnyAsync(bt => bt.TenantId == _tenant.TenantId && bt.VoucherId == voucher.Id, ct);
            if (hasBankSubledger)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Draft vouchers linked to bank subledger transactions cannot be edited directly. Create a new bank transaction instead.", 400);
            }

            voucher.BranchId = request.BranchId;
            voucher.VoucherType = request.VoucherType;
            voucher.PostingDate = request.PostingDate.HasValue && request.PostingDate.Value != default
                ? request.PostingDate.Value
                : voucher.PostingDate;
            voucher.Narration = check.Narration;
            voucher.ReferenceNo = check.ReferenceNo;
            voucher.TotalDebit = check.TotalDebit;
            voucher.TotalCredit = check.TotalCredit;

            _db.VoucherLines.RemoveRange(voucher.Lines);
            foreach (var l in check.Lines)
            {
                l.VoucherId = voucher.Id;
                _db.VoucherLines.Add(l);
            }

            var actor = _tenant.UserName ?? "system";
            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = voucher.BranchId,
                Module = "Accounts & Finance",
                Action = "Updated Draft Voucher",
                RefId = voucher.VoucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Updated Draft {voucher.VoucherNo}: {check.TotalDebit:N2} — {check.Narration}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Draft voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher edit conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var voucher = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (voucher is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(voucher.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to post vouchers in another branch.", 403);
            }

            if (voucher.Status == VoucherStatus.Reversed)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Reversed vouchers cannot be posted again.", 400);
            }

            if (voucher.Status != VoucherStatus.Draft)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Draft vouchers can be posted (current status: {voucher.Status}).", 400);
            }

            if (string.Equals(voucher.PostedBy, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Maker-checker violation: you cannot post a draft voucher you created.", 403);
            }

            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, voucher.BranchId, voucher.PostingDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var lineInputs = voucher.Lines.Select(l => new VoucherLineInput(l.AccountId, l.Debit, l.Credit, l.Memo)).ToList();
            var check = await ValidateVoucherRequestAsync(
                new CreateVoucherRequest(voucher.BranchId, voucher.VoucherType, voucher.PostingDate, voucher.Narration, voucher.ReferenceNo, lineInputs),
                voucher.Id,
                ct);

            if (!check.Ok)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, check.Error, check.StatusCode);
            }

            var draftNo = voucher.VoucherNo;
            var postedNo = await NextVoucherNoAsync(voucher.VoucherType, ct, 0);

            var draftBankTxs = await _db.BankTransactions
                .Where(bt => bt.TenantId == _tenant.TenantId && bt.VoucherId == voucher.Id)
                .ToListAsync(ct);
            if (draftBankTxs.Count > 0)
            {
                var affectedBankIds = draftBankTxs.Select(bt => bt.BankAccountId).Distinct().OrderBy(id => id).ToList();
                await LockBankAccountsAsync(affectedBankIds, ct);
                var bankMap = await _db.BankAccounts.AsNoTracking()
                    .Where(b => b.TenantId == _tenant.TenantId && affectedBankIds.Contains(b.Id))
                    .ToDictionaryAsync(b => b.Id, ct);

                foreach (var bt in draftBankTxs)
                {
                    if (!bankMap.TryGetValue(bt.BankAccountId, out var ba) || !ba.IsActive || !ba.IsVerified)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Cannot post draft bank transaction: bank account must be active and verified.", 400);
                    }
                    if (bt.Credit > 0m)
                    {
                        var bal = await GetBankAccountBalanceInternalAsync(bt.BankAccountId, ct);
                        if (bt.Credit > bal)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new VoucherOperationResultDto(false, $"Insufficient bank account balance ({ba.BankName}: ৳ {bal:N2}).", 400);
                        }
                    }
                    bt.Status = VoucherStatus.Posted;
                    bt.PostingDate = voucher.PostingDate;
                }
            }

            voucher.VoucherNo = postedNo;
            voucher.Status = VoucherStatus.Posted;
            voucher.PostedBy = actor;
            voucher.TotalDebit = check.TotalDebit;
            voucher.TotalCredit = check.TotalCredit;

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = voucher.BranchId,
                Module = "Accounts & Finance",
                Action = $"Posted Draft {voucher.VoucherType} Voucher",
                RefId = postedNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Posted draft {draftNo} as {postedNo}: {check.TotalDebit:N2} — {voucher.Narration}"
            };
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherPostDraftSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherPostDraftSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherPostDraftSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique voucher number. Please retry.", 409);
                    }
                    postedNo = await NextVoucherNoAsync(voucher.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = postedNo;
                    audit.RefId = postedNo;
                    audit.Details = $"Posted draft {draftNo} as {postedNo}: {check.TotalDebit:N2} — {voucher.Narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Draft voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher posting conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default) =>
        PostVoucherInternalAsync(request, isYearEndClosing: false, ct);

    public Task<VoucherOperationResultDto> PostYearEndClosingVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default)
    {
        if (!IsHeadOfficeRole)
            return Task.FromResult(new VoucherOperationResultDto(false, "Only Admin or Accountant roles can post Year-End Closing Journal Vouchers.", 403));

        if (request.VoucherType != VoucherType.JV)
            return Task.FromResult(new VoucherOperationResultDto(false, "Year-End Closing entries must use Journal Voucher (JV).", 400));

        return PostVoucherInternalAsync(request, isYearEndClosing: true, ct);
    }

    private async Task<VoucherOperationResultDto> PostVoucherInternalAsync(
        CreateVoucherRequest request,
        bool isYearEndClosing,
        CancellationToken ct)
    {
        var check = await ValidateVoucherRequestAsync(request, null, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var postDate = request.PostingDate.HasValue && request.PostingDate.Value != default
            ? request.PostingDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, request.BranchId, postDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var voucherNo = await NextVoucherNoAsync(request.VoucherType, ct, 0);
            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                VoucherNo = voucherNo,
                VoucherType = request.VoucherType,
                PostingDate = postDate,
                Narration = check.Narration,
                ReferenceNo = check.ReferenceNo,
                TotalDebit = check.TotalDebit,
                TotalCredit = check.TotalCredit,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                IsYearEndClosing = isYearEndClosing,
                Lines = check.Lines
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Accounts & Finance",
                Action = isYearEndClosing ? "Posted Year-End Closing JV" : $"Posted {request.VoucherType} Voucher",
                RefId = voucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"{voucherNo}: {check.TotalDebit:N2} — {check.Narration}"
            };

            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherPostSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherPostSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherPostSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique voucher number under concurrent requests. Please retry.", 409);
                    }
                    voucherNo = await NextVoucherNoAsync(request.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = voucherNo;
                    audit.RefId = voucherNo;
                    audit.Details = $"{voucherNo}: {check.TotalDebit:N2} — {check.Narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent voucher posting conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            return new VoucherOperationResultDto(false, "Reversal reason is required (max 500 characters).", 400);

        var actor = _tenant.UserName ?? "system";
        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var orig = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (orig is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(orig.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to reverse vouchers in another branch.", 403);
            }

            if (orig.Status != VoucherStatus.Posted)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Posted vouchers can be reversed (current status: {orig.Status}).", 400);
            }

            if (orig.ReversedVoucherId.HasValue)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "A reversing voucher cannot be reversed.", 400);
            }

            if (string.Equals(orig.PostedBy, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Maker-checker violation: you cannot reverse a voucher you posted.", 403);
            }

            var todayDate = DateOnly.FromDateTime(DateTime.UtcNow);
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(
                _db, _tenant.TenantId, orig.BranchId, new[] { orig.PostingDate, todayDate }, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var revNo = await NextVoucherNoAsync(VoucherType.JV, ct, 0);
            var reversing = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = orig.BranchId,
                VoucherNo = revNo,
                VoucherType = VoucherType.JV,
                PostingDate = todayDate,
                Narration = $"Reversal of {orig.VoucherNo}: {reason}",
                ReferenceNo = orig.VoucherNo,
                TotalDebit = orig.TotalCredit,
                TotalCredit = orig.TotalDebit,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                IsYearEndClosing = orig.IsYearEndClosing,
                ReversedVoucherId = orig.Id,
                Lines = orig.Lines.Select(l => new VoucherLine
                {
                    TenantId = _tenant.TenantId,
                    AccountId = l.AccountId,
                    Debit = l.Credit,
                    Credit = l.Debit,
                    Memo = $"Reversal: {l.Memo}"
                }).ToList()
            };

            var origBankTxs = await _db.BankTransactions
                .Where(bt => bt.TenantId == _tenant.TenantId && bt.VoucherId == orig.Id)
                .ToListAsync(ct);
            if (origBankTxs.Count > 0)
            {
                var affectedBankIds = origBankTxs.Select(bt => bt.BankAccountId).Distinct().OrderBy(id => id).ToList();
                await LockBankAccountsAsync(affectedBankIds, ct);
                var bankMap = await _db.BankAccounts.AsNoTracking()
                    .Where(b => b.TenantId == _tenant.TenantId && affectedBankIds.Contains(b.Id))
                    .ToDictionaryAsync(b => b.Id, ct);

                foreach (var bt in origBankTxs)
                {
                    if (bt.Debit > 0m)
                    {
                        var bal = await GetBankAccountBalanceInternalAsync(bt.BankAccountId, ct);
                        if (bt.Debit > bal)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            var bankName = bankMap.TryGetValue(bt.BankAccountId, out var ba) ? ba.BankName : "Bank Account";
                            return new VoucherOperationResultDto(false, $"Cannot reverse transaction: insufficient balance in {bankName} (৳ {bal:N2}).", 400);
                        }
                    }
                }

                var revRemark = $"Reversal of {orig.VoucherNo}: {reason}";
                if (revRemark.Length > 400) revRemark = revRemark[..400];

                foreach (var bt in origBankTxs)
                {
                    bt.Status = VoucherStatus.Reversed;
                    _db.BankTransactions.Add(new BankTransaction
                    {
                        TenantId = _tenant.TenantId,
                        BankAccountId = bt.BankAccountId,
                        VoucherId = reversing.Id,
                        BranchId = bt.BranchId,
                        CounterpartyBankAccountId = bt.CounterpartyBankAccountId,
                        ReversedBankTransactionId = bt.Id,
                        TxType = "Reversal",
                        PostingDate = reversing.PostingDate,
                        Debit = bt.Credit,
                        Credit = bt.Debit,
                        Status = VoucherStatus.Posted,
                        Remarks = revRemark
                    });
                }
            }

            orig.Status = VoucherStatus.Reversed;
            orig.ReversalReason = reason;
            orig.ReversedAtUtc = DateTime.UtcNow;

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = orig.BranchId,
                Module = "Accounts & Finance",
                Action = "Reversed Voucher",
                RefId = orig.VoucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Reversed {orig.VoucherNo} via {revNo}. Reason: {reason}"
            };

            _db.Vouchers.Add(reversing);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherRevSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherRevSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherRevSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique reversing voucher number. Please retry.", 409);
                    }
                    revNo = await NextVoucherNoAsync(VoucherType.JV, ct, attempt + 1);
                    reversing.VoucherNo = revNo;
                    audit.Details = $"Reversed {orig.VoucherNo} via {revNo}. Reason: {reason}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: orig.Id,
                VoucherNo: orig.VoucherNo,
                ReversingVoucherNo: revNo,
                TotalDebit: reversing.TotalDebit,
                TotalCredit: reversing.TotalCredit,
                Status: VoucherStatus.Reversed.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent voucher reversal conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    private async Task LockBankAccountsAsync(IReadOnlyList<Guid> bankAccountIds, CancellationToken ct)
    {
        if (!_db.Database.IsSqlServer() || bankAccountIds.Count == 0)
            return;

        foreach (var id in bankAccountIds)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM BankAccounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                ct);
        }
    }

    private async Task<decimal> GetBankAccountBalanceInternalAsync(Guid bankAccountId, CancellationToken ct)
    {
        var net = await _db.BankTransactions.AsNoTracking()
            .Where(bt => bt.TenantId == _tenant.TenantId
                && bt.BankAccountId == bankAccountId
                && bt.Voucher != null
                && bt.Voucher.TenantId == _tenant.TenantId
                && (bt.Voucher.Status == VoucherStatus.Posted || bt.Voucher.Status == VoucherStatus.Reversed))
            .Select(bt => (decimal?)(bt.Debit - bt.Credit))
            .SumAsync(ct);

        return R2(net ?? 0m);
    }

    private async Task<string> NextDraftVoucherNoAsync(VoucherType type, CancellationToken ct, int offset = 0)
    {
        var prefix = $"DRF-{type}-{DateTime.UtcNow.Year}-";
        var seq = await _db.Vouchers.AsNoTracking()
            .CountAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D4}";
        while (await _db.Vouchers.AsNoTracking().AnyAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D4}";
        }
        return vNo;
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct, int offset = 0)
    {
        var prefix = $"{type}-{DateTime.UtcNow.Year}-";
        var seq = await _db.Vouchers.AsNoTracking()
            .CountAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D4}";
        while (await _db.Vouchers.AsNoTracking().AnyAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D4}";
        }
        return vNo;
    }

    private static bool IsVoucherNoUniqueConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains("VoucherNo", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsDeadlockException(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && sqlEx.Number == 1205)
                return true;
        }
        return false;
    }
}
