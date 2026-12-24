using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class SavingsService : ISavingsService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public SavingsService(AppDbContext db, ITenantContext tenant)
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

    private static string? NormalizeMethod(string? method)
    {
        var m = string.IsNullOrWhiteSpace(method) ? "Cash" : method.Trim();
        if (m.Equals("Cash", StringComparison.OrdinalIgnoreCase)) return "Cash";
        if (m.Equals("Bank", StringComparison.OrdinalIgnoreCase)) return "Bank";
        if (m.Equals("Cheque", StringComparison.OrdinalIgnoreCase)) return "Cheque";
        return null;
    }

    public async Task<SavingsWorkspaceDto> GetWorkspaceAsync(
        string? tab = "accounts",
        Guid? accountId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var activeTab = tab is "periodic" or "deposit" or "withdraw" or "interest" or "balance" or "statement"
            ? tab
            : "accounts";

        var membersQ = _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Where(m => m.Status == MemberStatus.Active);
        if (IsBranchLocked)
            membersQ = membersQ.Where(m => m.BranchId == _tenant.BranchId!.Value);

        var activeMembers = await membersQ
            .OrderBy(m => m.MemberCode)
            .Select(m => new SavingsMemberOptionDto(
                m.Id,
                m.MemberCode,
                m.FullName,
                m.Branch != null ? m.Branch.NameEn : string.Empty))
            .ToListAsync(ct);

        var accResult = await GetAccountsAsync(null, null, search, ct);
        var accounts = accResult.Items;

        var wdrQ = _db.SavingsWithdrawalRequests.AsNoTracking()
            .Include(w => w.Member)
            .Include(w => w.SavingsAccount)
            .AsQueryable();
        if (IsBranchLocked)
            wdrQ = wdrQ.Where(w => w.BranchId == _tenant.BranchId!.Value);

        var pendingWithdrawalsCount = await wdrQ.CountAsync(w => w.Status == WithdrawalRequestStatus.Pending, ct);
        var withdrawals = await wdrQ
            .OrderByDescending(w => w.CreatedAtUtc)
            .Take(50)
            .Select(w => new SavingsWithdrawalRequestDto(
                w.Id,
                w.SavingsAccountId,
                w.SavingsAccount != null ? w.SavingsAccount.AccountNo : string.Empty,
                w.Member != null ? w.Member.MemberCode : string.Empty,
                w.Member != null ? w.Member.FullName : string.Empty,
                w.RequestCode,
                w.Amount,
                w.Reason,
                w.Status,
                w.RequestedBy,
                w.ApprovedBy,
                w.ApprovedAtUtc,
                w.DisbursedBy,
                w.DisbursedAtUtc,
                w.Remarks,
                w.CreatedAtUtc))
            .ToListAsync(ct);

        var savAcc2010 = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.AccountCode == "2010", ct);

        decimal glSavingsLiability = 0m;
        if (savAcc2010 is not null)
        {
            var vlQ = _db.VoucherLines.AsNoTracking()
                .Where(v => v.AccountId == savAcc2010.Id && v.Voucher != null && v.Voucher.Status == VoucherStatus.Posted);
            if (IsBranchLocked)
                vlQ = vlQ.Where(v => v.Voucher!.BranchId == _tenant.BranchId!.Value);
            glSavingsLiability = await vlQ.SumAsync(v => (decimal?)(v.Credit - v.Debit), ct) ?? 0m;
        }

        var selectedAccId = accountId.HasValue && accounts.Any(a => a.Id == accountId.Value)
            ? accountId
            : accounts.FirstOrDefault()?.Id;

        var passbookList = new List<SavingsTransactionDto>();
        if (selectedAccId.HasValue)
        {
            var selectedAcc = accounts.First(a => a.Id == selectedAccId.Value);
            var pbEntities = await _db.SavingsTransactions.AsNoTracking()
                .Include(t => t.Member)
                .Include(t => t.SavingsAccount!).ThenInclude(a => a.Branch)
                .Where(t => t.SavingsAccountId == selectedAccId.Value)
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.CreatedAtUtc)
                .ToListAsync(ct);

            var vchs = await _db.Vouchers.AsNoTracking()
                .Where(v => v.BranchId == selectedAcc.BranchId && v.Narration.Contains(selectedAcc.AccountNo))
                .Select(v => new { v.VoucherNo, v.Narration })
                .ToListAsync(ct);

            passbookList = pbEntities.Select(t =>
            {
                var vNo = vchs.FirstOrDefault(v => v.Narration.Contains(t.RefNo))?.VoucherNo;
                return MapTxDto(t, vNo);
            }).ToList();
        }

        var recentQ = _db.SavingsTransactions.AsNoTracking()
            .Include(t => t.Member)
            .Include(t => t.SavingsAccount!).ThenInclude(a => a.Branch)
            .Where(t => t.Type == SavingsTransactionType.Deposit);
        if (IsBranchLocked)
            recentQ = recentQ.Where(t => t.BranchId == _tenant.BranchId!.Value);

        var recentDeposits = (await recentQ
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Take(25)
            .ToListAsync(ct))
            .Select(t => MapTxDto(t, null))
            .ToList();

        var interestRuns = await _db.SavingsInterestRuns.AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(20)
            .Select(r => new SavingsInterestRunDto(
                r.Id,
                r.RunCode,
                r.PostingDate,
                r.AnnualRatePercent,
                r.PeriodMonths,
                r.AccountsCredited,
                r.TotalInterestPosted,
                r.PostedBy,
                r.CreatedAtUtc))
            .ToListAsync(ct);

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);

        return new SavingsWorkspaceDto(
            activeTab,
            selectedAccId,
            glSavingsLiability,
            pendingWithdrawalsCount,
            tenant?.NameEn ?? "GCTL Microcredit Management System",
            activeMembers,
            accounts,
            withdrawals,
            passbookList,
            recentDeposits,
            interestRuns);
    }

    public async Task<SavingsAccountListResultDto> GetAccountsAsync(
        Guid? branchId = null,
        Guid? memberId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(a => a.BranchId == effectiveBranchId.Value);

        if (memberId.HasValue)
            q = q.Where(a => a.MemberId == memberId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(a =>
                a.AccountNo.Contains(s) ||
                (a.Member != null && (a.Member.MemberCode.Contains(s) || a.Member.FullName.Contains(s))));
        }

        var accounts = await q.OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct);
        var accIds = accounts.Select(a => a.Id).ToList();

        var txAgg = accIds.Count == 0
            ? new()
            : await _db.SavingsTransactions.AsNoTracking()
                .Where(t => accIds.Contains(t.SavingsAccountId))
                .GroupBy(t => new { t.SavingsAccountId, t.Type })
                .Select(g => new { g.Key.SavingsAccountId, g.Key.Type, Total = g.Sum(x => x.Amount) })
                .ToListAsync(ct);

        var depTotals = new Dictionary<Guid, decimal>();
        var wdrTotals = new Dictionary<Guid, decimal>();
        foreach (var row in txAgg)
        {
            if (row.Type == SavingsTransactionType.Withdrawal)
                wdrTotals[row.SavingsAccountId] = wdrTotals.GetValueOrDefault(row.SavingsAccountId, 0m) + row.Total;
            else
                depTotals[row.SavingsAccountId] = depTotals.GetValueOrDefault(row.SavingsAccountId, 0m) + row.Total;
        }

        var dtos = accounts.Select(a =>
        {
            var freq = string.IsNullOrWhiteSpace(a.CollectionFrequency)
                ? (a.AccountType == SavingsAccountType.Daily ? "Daily" : (a.AccountType == SavingsAccountType.Dps ? "Monthly" : "Weekly"))
                : a.CollectionFrequency;

            return new SavingsAccountDto(
                a.Id,
                a.BranchId,
                a.MemberId,
                a.AccountNo,
                a.Member?.MemberCode ?? string.Empty,
                a.Member?.FullName ?? string.Empty,
                a.Branch?.NameEn ?? string.Empty,
                a.AccountType,
                freq,
                a.OpenedDate,
                a.Balance,
                a.IsActive,
                depTotals.GetValueOrDefault(a.Id, 0m),
                wdrTotals.GetValueOrDefault(a.Id, 0m));
        }).ToList();

        return new SavingsAccountListResultDto(R2(dtos.Sum(x => x.Balance)), dtos.Count, dtos);
    }

    public async Task<SavingsStatementDto?> GetStatementAsync(Guid accountId, CancellationToken ct = default)
    {
        var acc = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .Include(a => a.Transactions)
            .FirstOrDefaultAsync(a => a.Id == accountId, ct);

        if (acc is null || !CanAccessBranch(acc.BranchId))
            return null;

        var freq = string.IsNullOrWhiteSpace(acc.CollectionFrequency)
            ? (acc.AccountType == SavingsAccountType.Daily ? "Daily" : (acc.AccountType == SavingsAccountType.Dps ? "Monthly" : "Weekly"))
            : acc.CollectionFrequency;

        var txs = acc.Transactions
            .OrderBy(t => t.TransactionDate)
            .ThenBy(t => t.CreatedAtUtc)
            .Select(t => new SavingsTransactionDto(
                t.Id,
                t.SavingsAccountId,
                acc.AccountNo,
                acc.Member?.MemberCode ?? string.Empty,
                acc.Member?.FullName ?? string.Empty,
                acc.Branch?.NameEn ?? string.Empty,
                t.RefNo,
                t.TransactionDate,
                t.Type,
                t.Amount,
                t.BalanceAfter,
                t.PaymentMethod,
                t.PerformedBy,
                t.Remarks,
                null))
            .ToList();

        return new SavingsStatementDto(
            acc.Id,
            acc.AccountNo,
            acc.AccountType,
            freq,
            acc.OpenedDate,
            acc.Balance,
            acc.IsActive,
            acc.Member?.MemberCode ?? string.Empty,
            acc.Member?.FullName ?? string.Empty,
            acc.Member?.Phone,
            acc.Branch?.NameEn ?? string.Empty,
            txs);
    }

    public async Task<SavingsDepositReceiptDto?> GetDepositReceiptAsync(Guid transactionId, CancellationToken ct = default)
    {
        var tx = await _db.SavingsTransactions.AsNoTracking()
            .Include(t => t.Member)
            .Include(t => t.SavingsAccount!).ThenInclude(a => a.Branch)
            .FirstOrDefaultAsync(t => t.Id == transactionId, ct);

        if (tx is null || !CanAccessBranch(tx.BranchId))
            return null;

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        return new SavingsDepositReceiptDto(
            tx.Id,
            tx.RefNo,
            tx.TransactionDate,
            tx.Type,
            tx.Amount,
            tx.BalanceAfter,
            tx.PaymentMethod,
            tx.PerformedBy,
            tx.Remarks,
            tx.SavingsAccount?.AccountNo ?? string.Empty,
            tx.Member?.MemberCode ?? string.Empty,
            tx.Member?.FullName ?? string.Empty,
            tx.SavingsAccount?.Branch?.NameEn ?? string.Empty,
            tenant?.NameEn ?? "GCTL Microcredit",
            tenant?.MraLicenseNumber);
    }

    public async Task<SavingsOperationResult> OpenAccountAsync(
        OpenSavingsAccountRequest request,
        string collectionFrequency = "Weekly",
        DateOnly? openedDate = null,
        CancellationToken ct = default)
    {
        if (request.InitialDeposit < 0m)
            return new SavingsOperationResult(false, "Initial deposit cannot be negative.", 400);

        var method = NormalizeMethod(request.PaymentMethod);
        if (method is null)
            return new SavingsOperationResult(false, "Payment method must be Cash, Bank, or Cheque.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        async Task<SavingsOperationResult> ExecuteOpenAccountAsync()
        {
            await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

            try
            {
                await MemberRowLockHelper.AcquireMemberLockAsync(_db, _tenant.TenantId, request.MemberId, ct);

                var member = await _db.Members
                    .Include(m => m.Branch)
                    .FirstOrDefaultAsync(m => m.Id == request.MemberId, ct);
                if (member is null)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Member not found.", 404);
                }

                if (!CanAccessBranch(member.BranchId))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "You are not authorized to open savings accounts in another branch.", 403);
                }

                if (member.Status != MemberStatus.Active)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Only Active members can open a savings account.", 400);
                }

                if (member.Branch is not { IsActive: true })
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Member branch is inactive.", 400);
                }

                var init = R2(request.InitialDeposit);
                Dictionary<string, Guid>? coa = null;
                string? payCode = null;
                if (init > 0m)
                {
                    payCode = method is "Bank" or "Cheque" ? "1020" : "1010";
                    coa = await LoadActiveCoaAsync(new[] { payCode, "2010" }, ct);
                    if (!coa.ContainsKey(payCode))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, $"Accounting configuration incomplete: active GL account {payCode} is required.", 400);
                    }
                    if (!coa.ContainsKey("2010"))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL account 2010 (Member Savings Liability) is required.", 400);
                    }
                }

                var freq = collectionFrequency is "Daily" or "Weekly" or "Monthly" ? collectionFrequency : "Weekly";
                var openDt = openedDate.HasValue && openedDate.Value != default ? openedDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
                var actor = _tenant.UserName ?? "system";
                var role = _tenant.UserRole ?? AppRoles.LoanOfficer;
            var accNo = await NextAccountNoAsync(ct, 0);
            var acc = new SavingsAccount
            {
                TenantId = _tenant.TenantId,
                BranchId = member.BranchId,
                MemberId = member.Id,
                AccountNo = accNo,
                AccountType = request.AccountType,
                CollectionFrequency = freq,
                OpenedDate = openDt,
                Balance = init,
                IsActive = true
            };
            _db.SavingsAccounts.Add(acc);

            SavingsTransaction? initTx = null;
            Voucher? voucher = null;
            string? refNo = null;
            string? voucherNo = null;

            if (init > 0m && coa is not null && payCode is not null)
            {
                refNo = await NextTxRefAsync("STX", ct, 0);
                voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, 0);
                var narration = $"Savings Opening Deposit ({refNo}) - {accNo}";

                initTx = new SavingsTransaction
                {
                    TenantId = _tenant.TenantId,
                    BranchId = member.BranchId,
                    SavingsAccount = acc,
                    MemberId = member.Id,
                    TransactionDate = openDt,
                    RefNo = refNo,
                    Type = SavingsTransactionType.Deposit,
                    Amount = init,
                    BalanceAfter = init,
                    PaymentMethod = method,
                    PerformedBy = actor,
                    Remarks = "Initial opening deposit"
                };
                _db.SavingsTransactions.Add(initTx);

                voucher = BuildBalancedVoucher(
                    member.BranchId,
                    VoucherType.RV,
                    voucherNo,
                    openDt,
                    narration,
                    refNo,
                    coa[payCode],
                    coa["2010"],
                    init,
                    actor);
                _db.Vouchers.Add(voucher);
            }

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = member.BranchId,
                Module = "Savings",
                Action = "Opened Savings Account",
                RefId = accNo,
                ActorName = actor,
                ActorRole = role,
                Details = $"Opened {accNo} ({request.AccountType}) for {member.FullName}, Initial={init:N2}"
            };
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("SavingsOpenSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("SavingsOpenSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("SavingsOpenSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique savings account or reference number. Please retry.", 409);
                    }
                    accNo = await NextAccountNoAsync(ct, attempt + 1);
                    acc.AccountNo = accNo;
                    audit.RefId = accNo;
                    if (initTx is not null && voucher is not null)
                    {
                        refNo = await NextTxRefAsync("STX", ct, attempt + 1);
                        voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, attempt + 1);
                        initTx.RefNo = refNo;
                        voucher.VoucherNo = voucherNo;
                        voucher.ReferenceNo = refNo;
                        voucher.Narration = $"Savings Opening Deposit ({refNo}) - {accNo}";
                    }
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new SavingsOperationResult(
                true, null, 200,
                AccountId: acc.Id, AccountNo: acc.AccountNo,
                TransactionId: initTx?.Id, RefNo: refNo, VoucherNo: voucherNo,
                Amount: init, BalanceAfter: acc.Balance);
        }
            catch (Exception ex) when (IsDeadlockException(ex))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "Concurrent conflict while opening savings account. Please retry.", 409);
            }
            catch
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                throw;
            }
        }

        return ownsTx
            ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteOpenAccountAsync)
            : await ExecuteOpenAccountAsync();
    }

    public async Task<SavingsOperationResult> DepositAsync(
        SavingsDepositRequest request,
        string? collector = null,
        CancellationToken ct = default)
    {
        var amt = R2(request.Amount);
        if (amt <= 0m)
            return new SavingsOperationResult(false, "Deposit amount must be greater than zero.", 400);

        var method = NormalizeMethod(request.PaymentMethod);
        if (method is null)
            return new SavingsOperationResult(false, "Payment method must be Cash, Bank, or Cheque.", 400);

        var acc = await _db.SavingsAccounts
            .Include(a => a.Branch)
            .FirstOrDefaultAsync(a => a.Id == request.SavingsAccountId, ct);
        if (acc is null)
            return new SavingsOperationResult(false, "Savings account not found.", 404);

        if (!CanAccessBranch(acc.BranchId))
            return new SavingsOperationResult(false, "You are not authorized to post deposits for another branch.", 403);

        if (!acc.IsActive)
            return new SavingsOperationResult(false, "Savings account is inactive.", 400);

        if (acc.Branch is not { IsActive: true })
            return new SavingsOperationResult(false, "Savings account branch is inactive.", 400);

        var payCode = method is "Bank" or "Cheque" ? "1020" : "1010";
        var coa = await LoadActiveCoaAsync(new[] { payCode, "2010" }, ct);
        if (!coa.ContainsKey(payCode))
            return new SavingsOperationResult(false, $"Accounting configuration incomplete: active GL account {payCode} is required.", 400);
        if (!coa.ContainsKey("2010"))
            return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL account 2010 (Member Savings Liability) is required.", 400);

        var txDate = request.Date.HasValue && request.Date.Value != default
            ? request.Date.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var actor = _tenant.UserName ?? "system";
        var performer = string.IsNullOrWhiteSpace(collector) ? actor : collector.Trim();

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, acc.BranchId, txDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            acc.Balance = R2(acc.Balance + amt);
            var refNo = await NextTxRefAsync("SRP", ct, 0);
            var voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, 0);
            var narration = $"Savings Deposit ({refNo}) - {acc.AccountNo}";

            var savTx = new SavingsTransaction
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                SavingsAccountId = acc.Id,
                MemberId = acc.MemberId,
                TransactionDate = txDate,
                RefNo = refNo,
                Type = SavingsTransactionType.Deposit,
                Amount = amt,
                BalanceAfter = acc.Balance,
                PaymentMethod = method,
                PerformedBy = performer,
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? "Regular savings deposit" : request.Remarks.Trim()
            };

            var voucher = BuildBalancedVoucher(
                acc.BranchId,
                VoucherType.RV,
                voucherNo,
                txDate,
                narration,
                refNo,
                coa[payCode],
                coa["2010"],
                amt,
                actor);

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                Module = "Savings",
                Action = "Posted Savings Deposit",
                RefId = refNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Details = $"Deposited {amt:N2} via {method} into {acc.AccountNo}; Voucher={voucherNo}"
            };

            _db.SavingsTransactions.Add(savTx);
            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("SavingsDepSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("SavingsDepSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("SavingsDepSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique receipt or voucher number. Please retry.", 409);
                    }
                    refNo = await NextTxRefAsync("SRP", ct, attempt + 1);
                    voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, attempt + 1);
                    savTx.RefNo = refNo;
                    voucher.VoucherNo = voucherNo;
                    voucher.ReferenceNo = refNo;
                    voucher.Narration = $"Savings Deposit ({refNo}) - {acc.AccountNo}";
                    audit.RefId = refNo;
                    audit.Details = $"Deposited {amt:N2} via {method} into {acc.AccountNo}; Voucher={voucherNo}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new SavingsOperationResult(
                true, null, 200,
                AccountId: acc.Id, AccountNo: acc.AccountNo,
                TransactionId: savTx.Id, RefNo: refNo, VoucherNo: voucherNo,
                Amount: amt, BalanceAfter: acc.Balance);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Savings account was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Concurrent deposit conflict occurred. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<SavingsOperationResult> PostBatchPeriodicDepositAsync(
        BatchPeriodicDepositRequest request,
        CancellationToken ct = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            return new SavingsOperationResult(false, "Select at least one savings account with a positive amount.", 400);

        var amountById = request.Items
            .Where(i => i.Amount > 0m)
            .GroupBy(i => i.SavingsAccountId)
            .ToDictionary(g => g.Key, g => R2(g.Sum(x => x.Amount)));

        if (amountById.Count == 0)
            return new SavingsOperationResult(false, "Enter a positive deposit amount for selected accounts.", 400);

        var coa = await LoadActiveCoaAsync(new[] { "1010", "2010" }, ct);
        if (!coa.ContainsKey("1010") || !coa.ContainsKey("2010"))
            return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL accounts 1010 and 2010 are required.", 400);

        var accounts = await _db.SavingsAccounts
            .Include(a => a.Branch)
            .Where(a => amountById.Keys.Contains(a.Id) && a.IsActive)
            .ToListAsync(ct);

        if (accounts.Count == 0)
            return new SavingsOperationResult(false, "No active selected savings accounts found.", 400);

        if (accounts.Any(a => !CanAccessBranch(a.BranchId)))
            return new SavingsOperationResult(false, "You are not authorized to post batch deposits for another branch.", 403);

        var txDate = request.DepositDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : request.DepositDate;
        var branchIds = accounts.Select(a => a.BranchId).Distinct().OrderBy(id => id).ToList();
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            foreach (var bId in branchIds)
            {
                var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, bId, txDate, ct);
                if (!dateLock.IsOpen)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
                }
            }

            var seqStart = await GetNextTxSeqAsync("STX", ct);
            var vSeqOffset = 0;
            decimal grandTotal = 0m;
            var byBranch = new Dictionary<Guid, decimal>();
            var txs = new List<SavingsTransaction>();
            var vouchers = new List<Voucher>();

            foreach (var acc in accounts)
            {
                var amt = amountById[acc.Id];
                acc.Balance = R2(acc.Balance + amt);
                grandTotal = R2(grandTotal + amt);
                byBranch[acc.BranchId] = R2(byBranch.GetValueOrDefault(acc.BranchId, 0m) + amt);

                var refNo = $"STX-{DateTime.UtcNow.Year}-{seqStart++:D4}";
                while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo, ct))
                    refNo = $"STX-{DateTime.UtcNow.Year}-{seqStart++:D4}";

                var savTx = new SavingsTransaction
                {
                    TenantId = _tenant.TenantId,
                    BranchId = acc.BranchId,
                    SavingsAccountId = acc.Id,
                    MemberId = acc.MemberId,
                    TransactionDate = txDate,
                    RefNo = refNo,
                    Type = SavingsTransactionType.Deposit,
                    Amount = amt,
                    BalanceAfter = acc.Balance,
                    PaymentMethod = "Cash",
                    PerformedBy = actor,
                    Remarks = $"Batch {acc.AccountType} savings deposit"
                };
                txs.Add(savTx);
                _db.SavingsTransactions.Add(savTx);
            }

            foreach (var kv in byBranch)
            {
                var vNo = await NextVoucherNoAsync(VoucherType.RV, ct, vSeqOffset++);
                var v = BuildBalancedVoucher(
                    kv.Key,
                    VoucherType.RV,
                    vNo,
                    txDate,
                    $"Batch Daily/Weekly Savings Deposit ({txDate:yyyy-MM-dd})",
                    txDate.ToString("yyyy-MM-dd"),
                    coa["1010"],
                    coa["2010"],
                    kv.Value,
                    actor);
                vouchers.Add(v);
                _db.Vouchers.Add(v);
            }

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = _tenant.BranchId ?? accounts[0].BranchId,
                Module = "Savings",
                Action = "Posted Batch Periodic Savings",
                RefId = txDate.ToString("yyyy-MM-dd"),
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Details = $"Posted {accounts.Count} deposits totaling {grandTotal:N2}"
            });

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("SavingsBatchDepSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("SavingsBatchDepSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("SavingsBatchDepSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique batch receipt or voucher numbers under concurrent requests. Please retry.", 409);
                    }
                    var nextTxSeq = await GetNextTxSeqAsync("STX", ct) + attempt + 1;
                    foreach (var stx in txs)
                    {
                        var refNo = $"STX-{DateTime.UtcNow.Year}-{nextTxSeq++:D4}";
                        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo, ct))
                            refNo = $"STX-{DateTime.UtcNow.Year}-{nextTxSeq++:D4}";
                        stx.RefNo = refNo;
                    }
                    var retryVOffset = attempt + 1;
                    foreach (var v in vouchers)
                    {
                        v.VoucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, retryVOffset++);
                    }
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new SavingsOperationResult(
                true, null, 200,
                Amount: grandTotal,
                AccountsCredited: accounts.Count);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "A savings account was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Concurrent batch deposit conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<SavingsOperationResult> RequestWithdrawalAsync(
        RequestWithdrawalDto request,
        CancellationToken ct = default)
    {
        var amt = R2(request.Amount);
        if (amt <= 0m)
            return new SavingsOperationResult(false, "Withdrawal amount must be greater than zero.", 400);

        if (string.IsNullOrWhiteSpace(request.Reason))
            return new SavingsOperationResult(false, "Withdrawal reason is required.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        async Task<SavingsOperationResult> ExecuteRequestWithdrawalAsync()
        {
            await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

            try
            {
                // Lock order: Members -> SavingsAccounts to prevent deadlocks with MemberService.ChangeStatusAsync
                var targetMemberId = await _db.SavingsAccounts.AsNoTracking()
                    .Where(a => a.Id == request.SavingsAccountId)
                    .Select(a => (Guid?)a.MemberId)
                    .FirstOrDefaultAsync(ct);

                if (targetMemberId.HasValue)
                    await MemberRowLockHelper.AcquireMemberLockAsync(_db, _tenant.TenantId, targetMemberId.Value, ct);

                // Serialize concurrent withdrawal requests on the same SavingsAccount row
                await AcquireSavingsAccountUpdateLockAsync(request.SavingsAccountId, ct);

                var acc = await _db.SavingsAccounts
                    .Include(a => a.Branch)
                    .Include(a => a.Member)
                    .FirstOrDefaultAsync(a => a.Id == request.SavingsAccountId, ct);
                if (acc is null)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Savings account not found.", 404);
                }

                if (!CanAccessBranch(acc.BranchId))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "You are not authorized to request withdrawals for another branch.", 403);
                }

                if (acc.Member is null || acc.Member.Status == MemberStatus.Closed)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Cannot request withdrawal for a Closed member.", 400);
                }

                if (!acc.IsActive)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Savings account is inactive.", 400);
                }

            var reserved = await _db.SavingsWithdrawalRequests.AsNoTracking()
                .Where(w => w.SavingsAccountId == acc.Id &&
                            (w.Status == WithdrawalRequestStatus.Pending || w.Status == WithdrawalRequestStatus.Approved))
                .SumAsync(w => (decimal?)w.Amount, ct) ?? 0m;

            var available = R2(acc.Balance - reserved);
            if (amt > available)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, $"Requested withdrawal ({amt:N2}) exceeds available balance ({available:N2}) after pending/approved requests.", 400);
            }

            var actor = _tenant.UserName ?? "system";
            var reqCode = await NextRequestCodeAsync(ct, 0);
            var wr = new SavingsWithdrawalRequest
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                SavingsAccountId = acc.Id,
                MemberId = acc.MemberId,
                RequestCode = reqCode,
                Amount = amt,
                Reason = request.Reason.Trim(),
                Status = WithdrawalRequestStatus.Pending,
                RequestedBy = actor
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                Module = "Savings",
                Action = "Submitted Withdrawal Request",
                RefId = reqCode,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Details = $"Requested {amt:N2} from {acc.AccountNo}"
            };

            _db.SavingsWithdrawalRequests.Add(wr);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("WdrReqSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("WdrReqSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("WdrReqSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique withdrawal request code. Please retry.", 409);
                    }
                    reqCode = await NextRequestCodeAsync(ct, attempt + 1);
                    wr.RequestCode = reqCode;
                    audit.RefId = reqCode;
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new SavingsOperationResult(
                true, null, 200,
                AccountId: acc.Id, AccountNo: acc.AccountNo,
                RequestId: wr.Id, RequestCode: wr.RequestCode,
                Status: wr.Status.ToString(), Amount: wr.Amount);
        }
            catch (Exception ex) when (IsDeadlockException(ex))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "Concurrent withdrawal request conflict. Please retry.", 409);
            }
            catch
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                throw;
            }
        }

        return ownsTx
            ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteRequestWithdrawalAsync)
            : await ExecuteRequestWithdrawalAsync();
    }

    public async Task<SavingsOperationResult> ReviewWithdrawalAsync(
        Guid requestId,
        ReviewWithdrawalDto request,
        CancellationToken ct = default)
    {
        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var wr = await _db.SavingsWithdrawalRequests.FirstOrDefaultAsync(w => w.Id == requestId, ct);
            if (wr is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "Withdrawal request not found.", 404);
            }

            if (!CanAccessBranch(wr.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "You are not authorized to review withdrawal requests in another branch.", 403);
            }

            if (wr.Status != WithdrawalRequestStatus.Pending)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, $"Only Pending withdrawal requests can be reviewed (current: {wr.Status}).", 409);
            }

            var currentActor = _tenant.UserName ?? "system";
            if (string.Equals(wr.RequestedBy, currentActor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "Maker-Checker violation: You cannot approve or reject your own withdrawal request.", 403);
            }

            if (request.Approve)
            {
                await AcquireSavingsAccountUpdateLockAsync(wr.SavingsAccountId, ct);

                var acc = await _db.SavingsAccounts.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == wr.SavingsAccountId, ct);
                if (acc is null || !acc.IsActive)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, "Cannot approve withdrawal: savings account is missing or inactive.", 400);
                }

                var otherApprovedOrPending = await _db.SavingsWithdrawalRequests.AsNoTracking()
                    .Where(w => w.SavingsAccountId == wr.SavingsAccountId &&
                                w.Id != wr.Id &&
                                w.Status == WithdrawalRequestStatus.Approved)
                    .SumAsync(w => (decimal?)w.Amount, ct) ?? 0m;

                var availableForApproval = R2(acc.Balance - otherApprovedOrPending);
                if (wr.Amount > availableForApproval)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, $"Cannot approve withdrawal ({wr.Amount:N2}): available balance ({availableForApproval:N2}) is insufficient.", 400);
                }
            }

            wr.Status = request.Approve ? WithdrawalRequestStatus.Approved : WithdrawalRequestStatus.Rejected;
            wr.ApprovedBy = currentActor;
            wr.ApprovedAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(request.Remarks))
                wr.Remarks = request.Remarks.Trim();

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = wr.BranchId,
                Module = "Savings",
                Action = request.Approve ? "Approved Withdrawal" : "Rejected Withdrawal",
                RefId = wr.RequestCode,
                ActorName = currentActor,
                ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                Details = $"Withdrawal {wr.RequestCode} ({wr.Amount:N2}) {(request.Approve ? "Approved" : "Rejected")}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            return new SavingsOperationResult(
                true, null, 200,
                RequestId: wr.Id, RequestCode: wr.RequestCode,
                Status: wr.Status.ToString(), Amount: wr.Amount);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Withdrawal request was modified concurrently. Please refresh.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Concurrent withdrawal review conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<SavingsOperationResult> DisburseWithdrawalAsync(
        Guid requestId,
        string paymentMethod = "Cash",
        CancellationToken ct = default)
    {
        var method = NormalizeMethod(paymentMethod);
        if (method is null)
            return new SavingsOperationResult(false, "Payment method must be Cash, Bank, or Cheque.", 400);

        var wr = await _db.SavingsWithdrawalRequests
            .Include(w => w.SavingsAccount!).ThenInclude(a => a.Branch)
            .FirstOrDefaultAsync(w => w.Id == requestId, ct);

        if (wr is null || wr.SavingsAccount is null)
            return new SavingsOperationResult(false, "Withdrawal request not found.", 404);

        if (!CanAccessBranch(wr.BranchId))
            return new SavingsOperationResult(false, "You are not authorized to disburse withdrawals in another branch.", 403);

        if (wr.Status != WithdrawalRequestStatus.Approved)
            return new SavingsOperationResult(false, "Only Manager-Approved withdrawals can be disbursed.", 400);

        if (wr.Amount > wr.SavingsAccount.Balance)
            return new SavingsOperationResult(false, "Insufficient savings balance for withdrawal disbursement.", 400);

        var payCode = method is "Bank" or "Cheque" ? "1020" : "1010";
        var coa = await LoadActiveCoaAsync(new[] { payCode, "2010" }, ct);
        if (!coa.ContainsKey("2010"))
            return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL account 2010 (Member Savings Liability) is required.", 400);
        if (!coa.ContainsKey(payCode))
            return new SavingsOperationResult(false, $"Accounting configuration incomplete: active GL account {payCode} is required.", 400);

        var actor = _tenant.UserName ?? "system";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, wr.BranchId, today, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            wr.SavingsAccount.Balance = R2(wr.SavingsAccount.Balance - wr.Amount);
            wr.Status = WithdrawalRequestStatus.Disbursed;
            wr.DisbursedBy = actor;
            wr.DisbursedAtUtc = DateTime.UtcNow;

            var refNo = await NextTxRefAsync("SWP", ct, 0);
            var voucherNo = await NextVoucherNoAsync(VoucherType.PV, ct, 0);
            var narration = $"Savings Withdrawal ({refNo}) - {wr.SavingsAccount.AccountNo}";

            var savTx = new SavingsTransaction
            {
                TenantId = _tenant.TenantId,
                BranchId = wr.BranchId,
                SavingsAccountId = wr.SavingsAccountId,
                MemberId = wr.MemberId,
                TransactionDate = today,
                RefNo = refNo,
                Type = SavingsTransactionType.Withdrawal,
                Amount = wr.Amount,
                BalanceAfter = wr.SavingsAccount.Balance,
                PaymentMethod = method,
                PerformedBy = actor,
                Remarks = $"Disbursed withdrawal {wr.RequestCode}"
            };

            var voucher = BuildBalancedVoucher(
                wr.BranchId,
                VoucherType.PV,
                voucherNo,
                today,
                narration,
                refNo,
                coa["2010"],
                coa[payCode],
                wr.Amount,
                actor);

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = wr.BranchId,
                Module = "Savings",
                Action = "Disbursed Withdrawal",
                RefId = refNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Details = $"Paid {wr.Amount:N2} via {method} for {wr.RequestCode}; Voucher={voucherNo}"
            };

            _db.SavingsTransactions.Add(savTx);
            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("WdrDisbSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("WdrDisbSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("WdrDisbSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique withdrawal receipt or voucher number. Please retry.", 409);
                    }
                    refNo = await NextTxRefAsync("SWP", ct, attempt + 1);
                    voucherNo = await NextVoucherNoAsync(VoucherType.PV, ct, attempt + 1);
                    savTx.RefNo = refNo;
                    voucher.VoucherNo = voucherNo;
                    voucher.ReferenceNo = refNo;
                    voucher.Narration = $"Savings Withdrawal ({refNo}) - {wr.SavingsAccount.AccountNo}";
                    audit.RefId = refNo;
                    audit.Details = $"Paid {wr.Amount:N2} via {method} for {wr.RequestCode}; Voucher={voucherNo}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new SavingsOperationResult(
                true, null, 200,
                AccountId: wr.SavingsAccountId, AccountNo: wr.SavingsAccount.AccountNo,
                TransactionId: savTx.Id, RefNo: refNo,
                RequestId: wr.Id, RequestCode: wr.RequestCode,
                Status: wr.Status.ToString(), VoucherNo: voucherNo,
                Amount: wr.Amount, BalanceAfter: wr.SavingsAccount.Balance);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Withdrawal or savings account was modified concurrently. Please refresh.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Concurrent disbursement conflict occurred. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<SavingsOperationResult> PostBatchInterestAsync(
        PostSavingsInterestRequest request,
        DateOnly? postingDate = null,
        CancellationToken ct = default)
    {
        if (request.AnnualRatePercent <= 0m || request.AnnualRatePercent > 100m)
            return new SavingsOperationResult(false, "Annual interest rate must be between 0.01 and 100.", 400);

        if (request.PeriodMonths <= 0 || request.PeriodMonths > 60)
            return new SavingsOperationResult(false, "Period months must be between 1 and 60.", 400);

        if (request.MinEligibleBalance < 0m)
            return new SavingsOperationResult(false, "Minimum eligible balance cannot be negative.", 400);

        var coa = await LoadActiveCoaAsync(new[] { "5030", "2010" }, ct);
        if (!coa.ContainsKey("5030"))
            return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL account 5030 (Savings Interest Expense) is required.", 400);
        if (!coa.ContainsKey("2010"))
            return new SavingsOperationResult(false, "Accounting configuration incomplete: active GL account 2010 (Member Savings Liability) is required.", 400);

        var eligibleQ = _db.SavingsAccounts
            .Where(a => a.IsActive && a.Balance >= request.MinEligibleBalance);
        if (IsBranchLocked)
            eligibleQ = eligibleQ.Where(a => a.BranchId == _tenant.BranchId!.Value);

        var eligible = await eligibleQ.ToListAsync(ct);
        if (eligible.Count == 0)
            return new SavingsOperationResult(false, "No eligible active savings accounts found.", 400);

        var postDate = postingDate.HasValue && postingDate.Value != default
            ? postingDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var intBranchIds = eligible.Select(a => a.BranchId).Distinct().OrderBy(id => id).ToList();
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            foreach (var bId in intBranchIds)
            {
                var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, bId, postDate, ct);
                if (!dateLock.IsOpen)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new SavingsOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
                }
            }

            var runCode = await NextInterestRunCodeAsync(ct, 0);
            var txSeq = await GetNextTxSeqAsync("SINT-RCP-", ct);
            decimal totInt = 0m;
            var byBranch = new Dictionary<Guid, decimal>();
            int creditedCount = 0;

            var intTxs = new List<SavingsTransaction>();
            foreach (var acc in eligible)
            {
                var interest = R2(acc.Balance * (request.AnnualRatePercent / 100m) * (request.PeriodMonths / 12m));
                if (interest <= 0m) continue;

                acc.Balance = R2(acc.Balance + interest);
                totInt = R2(totInt + interest);
                creditedCount++;
                byBranch[acc.BranchId] = R2(byBranch.GetValueOrDefault(acc.BranchId, 0m) + interest);

                var refNo = $"SINT-RCP-{txSeq++:D4}";
                while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo, ct))
                    refNo = $"SINT-RCP-{txSeq++:D4}";

                var intTx = new SavingsTransaction
                {
                    TenantId = _tenant.TenantId,
                    BranchId = acc.BranchId,
                    SavingsAccountId = acc.Id,
                    MemberId = acc.MemberId,
                    TransactionDate = postDate,
                    RefNo = refNo,
                    Type = SavingsTransactionType.InterestCredit,
                    Amount = interest,
                    BalanceAfter = acc.Balance,
                    PaymentMethod = "Interest Credit",
                    PerformedBy = actor,
                    Remarks = $"Savings interest ({runCode})"
                };
                intTxs.Add(intTx);
                _db.SavingsTransactions.Add(intTx);
            }

            if (creditedCount == 0 || totInt <= 0m)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SavingsOperationResult(false, "Calculated interest was zero for all eligible accounts.", 400);
            }

            var vOffset = 0;
            string? firstVoucherNo = null;
            var intVouchers = new List<Voucher>();
            foreach (var kv in byBranch)
            {
                var vNo = await NextVoucherNoAsync(VoucherType.JV, ct, vOffset++);
                firstVoucherNo ??= vNo;
                var v = BuildBalancedVoucher(
                    kv.Key,
                    VoucherType.JV,
                    vNo,
                    postDate,
                    $"Savings Interest Credit ({runCode})",
                    runCode,
                    coa["5030"],
                    coa["2010"],
                    kv.Value,
                    actor);
                intVouchers.Add(v);
                _db.Vouchers.Add(v);
            }

            var interestRun = new SavingsInterestRun
            {
                TenantId = _tenant.TenantId,
                RunCode = runCode,
                PostingDate = postDate,
                AnnualRatePercent = request.AnnualRatePercent,
                PeriodMonths = request.PeriodMonths,
                AccountsCredited = creditedCount,
                TotalInterestPosted = totInt,
                PostedBy = actor
            };
            _db.SavingsInterestRuns.Add(interestRun);

            var intAudit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = _tenant.BranchId ?? eligible[0].BranchId,
                Module = "Savings",
                Action = "Posted Batch Interest",
                RefId = runCode,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Credited {totInt:N2} across {creditedCount} accounts ({request.AnnualRatePercent}% / {request.PeriodMonths}m)"
            };
            _db.AuditLogs.Add(intAudit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("SavingsIntSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("SavingsIntSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("SavingsIntSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SavingsOperationResult(false, "Unable to allocate unique interest run, receipt, or voucher number under concurrent requests. Please retry.", 409);
                    }
                    runCode = await NextInterestRunCodeAsync(ct, attempt + 1);
                    interestRun.RunCode = runCode;
                    intAudit.RefId = runCode;
                    var nextTxSeq = await GetNextTxSeqAsync("SINT-RCP-", ct) + attempt + 1;
                    foreach (var stx in intTxs)
                    {
                        var refNo = $"SINT-RCP-{nextTxSeq++:D4}";
                        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo, ct))
                            refNo = $"SINT-RCP-{nextTxSeq++:D4}";
                        stx.RefNo = refNo;
                        stx.Remarks = $"Savings interest ({runCode})";
                    }
                    var retryVOffset = attempt + 1;
                    firstVoucherNo = null;
                    foreach (var v in intVouchers)
                    {
                        v.VoucherNo = await NextVoucherNoAsync(VoucherType.JV, ct, retryVOffset++);
                        v.ReferenceNo = runCode;
                        v.Narration = $"Savings Interest Credit ({runCode})";
                        firstVoucherNo ??= v.VoucherNo;
                    }
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new SavingsOperationResult(
                true, null, 200,
                RefNo: runCode,
                VoucherNo: firstVoucherNo,
                Amount: totInt,
                AccountsCredited: creditedCount);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "A savings account was modified concurrently during interest run. Please retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SavingsOperationResult(false, "Concurrent interest posting conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    private async Task<Dictionary<string, Guid>> LoadActiveCoaAsync(string[] codes, CancellationToken ct)
    {
        return await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive && codes.Contains(a.AccountCode))
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id, ct);
    }

    private Voucher BuildBalancedVoucher(
        Guid branchId,
        VoucherType type,
        string voucherNo,
        DateOnly postingDate,
        string narration,
        string referenceNo,
        Guid debitAccountId,
        Guid creditAccountId,
        decimal amount,
        string actor)
    {
        return new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = type,
            PostingDate = postingDate,
            Narration = narration,
            ReferenceNo = referenceNo,
            TotalDebit = amount,
            TotalCredit = amount,
            Status = VoucherStatus.Posted,
            PostedBy = actor,
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = debitAccountId, Debit = amount, Credit = 0m, Memo = narration },
                new() { TenantId = _tenant.TenantId, AccountId = creditAccountId, Debit = 0m, Credit = amount, Memo = narration }
            }
        };
    }

    private static SavingsTransactionDto MapTxDto(SavingsTransaction t, string? voucherNo) => new(
        t.Id,
        t.SavingsAccountId,
        t.SavingsAccount?.AccountNo ?? string.Empty,
        t.Member?.MemberCode ?? string.Empty,
        t.Member?.FullName ?? string.Empty,
        t.SavingsAccount?.Branch?.NameEn ?? string.Empty,
        t.RefNo,
        t.TransactionDate,
        t.Type,
        t.Amount,
        t.BalanceAfter,
        t.PaymentMethod,
        t.PerformedBy,
        t.Remarks,
        voucherNo);

    private async Task AcquireSavingsAccountUpdateLockAsync(Guid savingsAccountId, CancellationToken ct)
    {
        if (_db.Database.IsSqlServer())
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM SavingsAccounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {savingsAccountId} AND TenantId = {_tenant.TenantId}",
                ct);
        }
    }

    private static bool IsUniqueCodeConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                (sqlEx.Message.Contains("AccountNo", StringComparison.OrdinalIgnoreCase) ||
                 sqlEx.Message.Contains("RefNo", StringComparison.OrdinalIgnoreCase) ||
                 sqlEx.Message.Contains("RequestCode", StringComparison.OrdinalIgnoreCase) ||
                 sqlEx.Message.Contains("RunCode", StringComparison.OrdinalIgnoreCase) ||
                 sqlEx.Message.Contains("VoucherNo", StringComparison.OrdinalIgnoreCase)))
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

    private async Task<string> NextAccountNoAsync(CancellationToken ct, int offset)
    {
        var prefix = $"SAV-{DateTime.UtcNow.Year}-";
        var seq = await _db.SavingsAccounts.CountAsync(a => a.AccountNo.StartsWith(prefix), ct) + 1 + offset;
        var code = $"{prefix}{seq:D4}";
        while (await _db.SavingsAccounts.AnyAsync(a => a.AccountNo == code, ct))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private async Task<int> GetNextTxSeqAsync(string prefixTag, CancellationToken ct)
    {
        var prefix = prefixTag.EndsWith('-') ? prefixTag : $"{prefixTag}-{DateTime.UtcNow.Year}-";
        return await _db.SavingsTransactions.CountAsync(t => t.RefNo.StartsWith(prefix), ct) + 1;
    }

    private async Task<string> NextTxRefAsync(string prefixTag, CancellationToken ct, int offset)
    {
        var prefix = $"{prefixTag}-{DateTime.UtcNow.Year}-";
        var seq = await _db.SavingsTransactions.CountAsync(t => t.RefNo.StartsWith(prefix), ct) + 1 + offset;
        var code = $"{prefix}{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == code, ct))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private async Task<string> NextRequestCodeAsync(CancellationToken ct, int offset)
    {
        var prefix = $"WDR-{DateTime.UtcNow.Year}-";
        var seq = await _db.SavingsWithdrawalRequests.CountAsync(w => w.RequestCode.StartsWith(prefix), ct) + 1 + offset;
        var code = $"{prefix}{seq:D4}";
        while (await _db.SavingsWithdrawalRequests.AnyAsync(w => w.RequestCode == code, ct))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private async Task<string> NextInterestRunCodeAsync(CancellationToken ct, int offset)
    {
        var prefix = $"SINT-{DateTime.UtcNow.Year}-";
        var seq = await _db.SavingsInterestRuns.CountAsync(r => r.RunCode.StartsWith(prefix), ct) + 1 + offset;
        var code = $"{prefix}{seq:D4}";
        while (await _db.SavingsInterestRuns.AnyAsync(r => r.RunCode == code, ct))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct, int offset)
    {
        var prefix = $"{type}-{DateTime.UtcNow:yyyyMMdd}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D3}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D3}";
        }
        return vNo;
    }
}
