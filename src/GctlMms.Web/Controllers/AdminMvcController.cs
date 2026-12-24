using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer}")]
public class AdminMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminMvcController(AppDbContext db, ITenantContext tenant, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _tenant = tenant;
        _userManager = userManager;
    }

    [RequirePermission("reports", PermissionOperation.View)]
    public async Task<IActionResult> Reports()
    {
        if (!_tenant.HasTenant || _tenant.TenantId == Guid.Empty)
            return Forbid();

        var isHeadOfficeRole = _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;
        Guid? scopedBranchId = null;
        if (!isHeadOfficeRole)
        {
            if (!_tenant.BranchId.HasValue || _tenant.BranchId.Value == Guid.Empty)
                return Forbid();
            scopedBranchId = _tenant.BranchId.Value;
        }

        ViewData["Title"] = "MIS Reports & PAR Analysis";

        var tenantId = _tenant.TenantId;
        var branchesQuery = _db.Branches.AsNoTracking().Where(b => b.TenantId == tenantId);
        var membersQuery = _db.Members.AsNoTracking().Where(m => m.TenantId == tenantId);
        var loansQuery = _db.Loans.AsNoTracking().Where(l => l.TenantId == tenantId);
        var savingsQuery = _db.SavingsAccounts.AsNoTracking().Where(s => s.TenantId == tenantId);
        var collectionsQuery = _db.LoanCollections.AsNoTracking().Where(c => c.TenantId == tenantId && c.Status == CollectionStatus.Posted);
        var auditQuery = _db.AuditLogs.AsNoTracking().Where(a => a.TenantId == tenantId);

        if (scopedBranchId.HasValue)
        {
            var bId = scopedBranchId.Value;
            branchesQuery = branchesQuery.Where(b => b.Id == bId);
            membersQuery = membersQuery.Where(m => m.BranchId == bId);
            loansQuery = loansQuery.Where(l => l.BranchId == bId);
            savingsQuery = savingsQuery.Where(s => s.BranchId == bId);
            collectionsQuery = collectionsQuery.Where(c => c.BranchId == bId);
            auditQuery = auditQuery.Where(a => a.BranchId == bId);
        }

        var branches = await branchesQuery.OrderBy(b => b.BranchCode).ToListAsync();
        var members = await membersQuery.ToListAsync();
        var loans = await loansQuery.Include(l => l.ScheduleItems).ToListAsync();
        var savings = await savingsQuery.ToListAsync();
        var collections = await collectionsQuery.ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var branchRows = branches.Select(b =>
        {
            var bLoans = loans.Where(l => l.BranchId == b.Id && l.Status == LoanStatus.Active).ToList();
            var outPrin = bLoans.Sum(l => l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid));
            var par1 = bLoans
                .Where(l => l.ScheduleItems.Any(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance && s.DueDate < today))
                .Sum(l => l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid));

            return new BranchMisRow(
                b.BranchCode, b.NameEn,
                members.Count(m => m.BranchId == b.Id),
                bLoans.Count,
                outPrin,
                savings.Where(s => s.BranchId == b.Id).Sum(s => s.Balance),
                collections.Where(c => c.BranchId == b.Id).Sum(c => c.TotalPaid),
                outPrin > 0 ? Math.Round(par1 * 100m / outPrin, 2) : 0m
            );
        }).ToList();

        ViewBag.AuditLogs = await auditQuery
            .OrderByDescending(a => a.TimestampUtc)
            .Take(30)
            .ToListAsync();

        return View("~/Views/Admin/Reports.cshtml", branchRows);
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Users()
    {
        ViewData["Title"] = "User Management (RBAC)";
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();

        var users = await _userManager.Users
            .Where(u => u.TenantId == _tenant.TenantId && u.MemberId == null)
            .OrderBy(u => u.UserName)
            .ToListAsync();

        var list = new List<StaffUserRow>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            list.Add(new StaffUserRow(u.Id, u.UserName ?? "", u.FullName, u.Email ?? "", roles.FirstOrDefault() ?? "", u.BranchId, u.IsActive, u.SignatureBase64));
        }

        return View("~/Views/Admin/Users.cshtml", list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> CreateUser(string fullName, string username, string password, string role, Guid? branchId, string? email, string? signatureBase64 = null)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            TempData["Error"] = "Full Name, Username and Password are required.";
            return RedirectToAction(nameof(Users));
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            UserName = username.Trim(),
            FullName = fullName.Trim(),
            Email = email?.Trim(),
            SignatureBase64 = string.IsNullOrWhiteSpace(signatureBase64) ? null : signatureBase64.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };
        var res = await _userManager.CreateAsync(user, password);
        if (!res.Succeeded)
        {
            TempData["Error"] = string.Join("; ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Users));
        }

        await _userManager.AddToRoleAsync(user, role);
        TempData["Success"] = $"Staff user '{username}' ({role}) created.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> UpdateUserSignature(Guid id, string? signatureBase64, bool remove = false)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        user.SignatureBase64 = remove || string.IsNullOrWhiteSpace(signatureBase64) ? null : signatureBase64.Trim();
        await _userManager.UpdateAsync(user);

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = user.BranchId ?? _tenant.BranchId ?? Guid.Empty,
            Module = "User Management",
            Action = remove ? "Removed Signature" : "Uploaded Signature",
            RefId = user.UserName ?? user.Id.ToString(),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Signature {(remove ? "removed" : "updated")} for {user.FullName}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = remove ? $"Signature removed for {user.FullName}." : $"Signature saved for {user.FullName}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ChangeUserRole(Guid id, string role)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToAction(nameof(Users));
        }
        if (user.UserName == "admin")
        {
            TempData["Error"] = "Primary admin role cannot be changed.";
            return RedirectToAction(nameof(Users));
        }

        var validRoles = new[] { AppRoles.Admin, AppRoles.Manager, AppRoles.Accountant, AppRoles.LoanOfficer, AppRoles.Cashier, AppRoles.Member };
        if (!validRoles.Contains(role))
        {
            TempData["Error"] = "Invalid role selected.";
            return RedirectToAction(nameof(Users));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, role);

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = user.BranchId ?? Guid.Empty,
            Module = "User Management",
            Action = "Changed User Role",
            RefId = user.UserName ?? user.Id.ToString(),
            ActorName = _tenant.UserName ?? "admin",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Changed {user.UserName} role to {role}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"User '{user.UserName}' role updated to {role}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ToggleUser(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is not null && user.UserName != "admin")
        {
            user.IsActive = !user.IsActive;
            await _userManager.UpdateAsync(user);
            TempData["Success"] = $"User '{user.UserName}' status changed to {(user.IsActive ? "Active" : "Inactive")}.";
        }
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Settings()
    {
        ViewData["Title"] = "Organization Settings";
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.TenantId == _tenant.TenantId && a.IsActive)
            .OrderBy(a => a.AccountCode)
            .ToListAsync();
        ViewBag.AssetAccounts = coa.Where(a => a.Category == AccountCategory.Asset).ToList();
        ViewBag.ExpenseAccounts = coa.Where(a => a.Category == AccountCategory.Expense).ToList();
        ViewBag.IncomeAccounts = coa.Where(a => a.Category == AccountCategory.Income).ToList();
        return View("~/Views/Admin/Settings.cshtml", tenant);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SaveSettings(
        string nameEn,
        string nameBn,
        string shortName,
        string? mraLicenseNumber,
        string? address,
        string? phone,
        string fiscalYear,
        string? cashGlAccountCode = null,
        string? cashShortageGlAccountCode = null,
        string? cashExcessGlAccountCode = null)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        if (tenant is null) return NotFound();

        var cashCode = string.IsNullOrWhiteSpace(cashGlAccountCode) ? null : cashGlAccountCode.Trim();
        var shortageCode = string.IsNullOrWhiteSpace(cashShortageGlAccountCode) ? null : cashShortageGlAccountCode.Trim();
        var excessCode = string.IsNullOrWhiteSpace(cashExcessGlAccountCode) ? null : cashExcessGlAccountCode.Trim();

        if (cashCode is not null)
        {
            var valid = await _db.ChartOfAccounts.AsNoTracking()
                .AnyAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == cashCode && a.IsActive && a.Category == AccountCategory.Asset);
            if (!valid)
            {
                TempData["Error"] = $"Invalid Cash GL Account '{cashCode}': must be an active Asset account.";
                return RedirectToAction(nameof(Settings));
            }
        }
        if (shortageCode is not null)
        {
            var valid = await _db.ChartOfAccounts.AsNoTracking()
                .AnyAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == shortageCode && a.IsActive && a.Category == AccountCategory.Expense);
            if (!valid)
            {
                TempData["Error"] = $"Invalid Cash Shortage GL Account '{shortageCode}': must be an active Expense account.";
                return RedirectToAction(nameof(Settings));
            }
        }
        if (excessCode is not null)
        {
            var valid = await _db.ChartOfAccounts.AsNoTracking()
                .AnyAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == excessCode && a.IsActive && a.Category == AccountCategory.Income);
            if (!valid)
            {
                TempData["Error"] = $"Invalid Cash Excess GL Account '{excessCode}': must be an active Income account.";
                return RedirectToAction(nameof(Settings));
            }
        }

        tenant.NameEn = nameEn.Trim();
        tenant.NameBn = nameBn.Trim();
        tenant.ShortName = shortName.Trim();
        tenant.MraLicenseNumber = mraLicenseNumber?.Trim();
        tenant.Address = address?.Trim();
        tenant.Phone = phone?.Trim();
        tenant.FiscalYear = fiscalYear.Trim();
        tenant.CashGlAccountCode = cashCode;
        tenant.CashShortageGlAccountCode = shortageCode;
        tenant.CashExcessGlAccountCode = excessCode;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Organization settings updated.";
        return RedirectToAction(nameof(Settings));
    }

    private static readonly (string Key, string Title, string Kind)[] ModuleCatalog =
    {
        ("dashboard", "Dashboard", "Page"),
        ("branches", "Branch Management", "Page"),

        ("members", "Member Management", "Page"),
        ("members.register", "Member Registration", "Tab"),
        ("members.list", "Member List", "Tab"),
        ("members.profile", "Member Profile", "Tab"),
        ("members.nid", "NID Information", "Tab"),
        ("members.nominee", "Nominee Information", "Tab"),
        ("members.verification", "Member Verification", "Tab"),
        ("members.status", "Member Status", "Tab"),

        ("loans", "Loan Management", "Page"),
        ("loans.application", "Loan Application", "Tab"),
        ("loans.verification", "Loan Verification", "Tab"),
        ("loans.approval", "Loan Approval", "Tab"),
        ("loans.disbursement", "Loan Disbursement", "Tab"),
        ("loans.schedule", "Loan Schedule", "Tab"),
        ("loans.renewal", "Loan Renewal", "Tab"),
        ("loans.closing", "Loan Settlement & Closure", "Tab"),

        ("collections", "Collection Management", "Page"),
        ("collections.daily", "Daily Installment Collection", "Tab"),
        ("collections.weekly", "Weekly Collection", "Tab"),
        ("collections.monthly", "Monthly Collection", "Tab"),
        ("collections.due", "Due Collection", "Tab"),
        ("collections.advance", "Advance Collection", "Tab"),
        ("collections.overdue", "Overdue, DPD & PAR", "Tab"),
        ("collections.recovery", "Recovery Management", "Tab"),
        ("collections.receipts", "Collection Receipt", "Tab"),

        ("savings", "Savings Management", "Page"),
        ("savings.accounts", "Savings Account", "Tab"),
        ("savings.periodic", "Daily/Weekly Savings", "Tab"),
        ("savings.deposit", "Savings Deposit", "Tab"),
        ("savings.withdraw", "Savings Withdrawal", "Tab"),
        ("savings.interest", "Savings Interest Calculation", "Tab"),
        ("savings.balance", "Savings Balance", "Tab"),
        ("savings.statement", "Savings Statement", "Tab"),

        ("accounting", "Accounts & Finance", "Page"),
        ("accounting.cashbook", "Cash Book", "Tab"),
        ("accounting.ledger", "General Ledger", "Tab"),
        ("accounting.vouchers", "Voucher Management", "Tab"),
        ("accounting.income-expense", "Income & Expense", "Tab"),
        ("accounting.bank", "Bank Transactions", "Tab"),
        ("accounting.trial-balance", "Trial Balance", "Tab"),
        ("accounting.balance-sheet", "Balance Sheet", "Tab"),

        ("groups", "Group Lending", "Page"),
        ("groups.samity", "Samity / Group", "Tab"),
        ("groups.loans", "Group Loans", "Tab"),
        ("groups.collection", "Group Collection", "Tab"),
        ("groups.performance", "Group Performance", "Tab"),
        ("groups.products", "Loan Products", "Tab"),
        ("groups.sms", "SMS Reminders", "Tab"),

        ("ops", "Operations & Control", "Page"),
        ("ops.handover", "Cash Handover", "Tab"),
        ("ops.dayend", "Day-End Close", "Tab"),
        ("ops.rescheduling", "Loan Rescheduling", "Tab"),
        ("ops.audit", "Audit Trail", "Tab"),

        ("reports", "Reports", "Page"),
        ("users", "User Management", "Page"),
        ("access-control", "Access Control", "Page"),
        ("settings", "System Settings", "Page")
    };

    private static readonly string[] ManagedRoles =
    {
        AppRoles.Admin, AppRoles.Manager, AppRoles.Accountant, AppRoles.LoanOfficer, AppRoles.Cashier, AppRoles.Member
    };

    private static (bool View, bool Add, bool Edit, bool Delete, bool Print) DefaultPerm(string role, string mod)
    {
        var baseMod = mod.Split('.')[0];
        return role switch
        {
            AppRoles.Admin => (true, true, true, true, true),
            AppRoles.Manager => baseMod switch
            {
                "users" or "access-control" or "settings" => (false, false, false, false, false),
                "accounting" or "reports" => (true, false, false, false, true),
                _ => (true, true, true, false, true)
            },
            AppRoles.Accountant => baseMod switch
            {
                "accounting" => (true, true, true, true, true),
                "savings" or "collections" or "reports" or "ops" => (true, true, false, false, true),
                "dashboard" or "branches" or "members" or "loans" => (true, false, false, false, true),
                _ => (false, false, false, false, false)
            },
            AppRoles.LoanOfficer => baseMod switch
            {
                "dashboard" or "members" or "loans" or "collections" or "savings" or "ops" => (true, true, true, false, true),
                "reports" => (true, false, false, false, true),
                _ => (false, false, false, false, false)
            },
            AppRoles.Cashier => baseMod switch
            {
                "dashboard" or "members" => (true, false, false, false, false),
                "loans" or "collections" or "savings" or "accounting" or "ops" => (true, true, false, false, true),
                _ => (false, false, false, false, false)
            },
            _ => baseMod == "dashboard" ? (true, false, false, false, false) : (false, false, false, false, false)
        };
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AccessControl(string? scope = "Role", string? key = AppRoles.Admin, string? role = null)
    {
        ViewData["Title"] = "Access Control";
        if (!string.IsNullOrWhiteSpace(role)) { scope = "Role"; key = role; }
        var isUserScope = string.Equals(scope, "User", StringComparison.OrdinalIgnoreCase);

        var users = await _userManager.Users
            .Where(u => u.TenantId == _tenant.TenantId)
            .OrderBy(u => u.UserName)
            .ToListAsync();
        var userRecords = new List<AcTargetRow>();
        int idx = 1;
        foreach (var r in ManagedRoles)
        {
            userRecords.Add(new AcTargetRow("Role", r, (idx++).ToString("D4"), r, ""));
        }
        foreach (var u in users)
        {
            var rList = await _userManager.GetRolesAsync(u);
            var uRole = rList.FirstOrDefault() ?? "";
            userRecords.Add(new AcTargetRow("User", u.UserName ?? "", (idx++).ToString("D4"), u.FullName, uRole));
        }

        string storageKey;
        string displayId;
        string displayName;
        string selectedRoleFallback = AppRoles.Admin;

        if (isUserScope)
        {
            var targetUser = userRecords.FirstOrDefault(x => x.Scope == "User" && string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            if (targetUser is null)
            {
                isUserScope = false;
                storageKey = AppRoles.Admin;
                displayId = $"{AppRoles.Admin} [Role]";
                displayName = AppRoles.Admin;
            }
            else
            {
                storageKey = $"User:{targetUser.Key}";
                displayId = $"{targetUser.Key} [User]";
                displayName = targetUser.Name;
                selectedRoleFallback = ManagedRoles.Contains(targetUser.Sub) ? targetUser.Sub : AppRoles.LoanOfficer;
            }
        }
        else
        {
            var selectedRole = ManagedRoles.Contains(key) ? key! : AppRoles.Admin;
            storageKey = selectedRole;
            displayId = $"{selectedRole} [Role]";
            displayName = selectedRole;
            selectedRoleFallback = selectedRole;
        }

        var existing = await _db.RolePermissions.ToListAsync();
        bool addedAny = false;
        foreach (var r in ManagedRoles)
        {
            foreach (var m in ModuleCatalog)
            {
                if (!existing.Any(x => x.RoleName == r && x.ModuleKey == m.Key))
                {
                    var d = DefaultPerm(r, m.Key);
                    var rp = new RolePermission
                    {
                        TenantId = _tenant.TenantId,
                        RoleName = r,
                        ModuleKey = m.Key,
                        ModuleTitle = m.Title,
                        CanView = d.View,
                        CanAdd = d.Add,
                        CanEdit = d.Edit,
                        CanDelete = d.Delete,
                        CanPrint = d.Print
                    };
                    _db.RolePermissions.Add(rp);
                    existing.Add(rp);
                    addedAny = true;
                }
            }
        }
        if (addedAny) await _db.SaveChangesAsync();

        var catalogKeys = ModuleCatalog.Select(m => m.Key).ToHashSet();
        var effectiveKey = isUserScope && !existing.Any(x => x.RoleName == storageKey)
            ? selectedRoleFallback
            : storageKey;

        var roleRows = existing.Where(x => x.RoleName == effectiveKey && catalogKeys.Contains(x.ModuleKey))
            .OrderBy(x => Array.FindIndex(ModuleCatalog, m => m.Key == x.ModuleKey))
            .ToList();

        ViewBag.SelectedScope = isUserScope ? "User" : "Role";
        ViewBag.SelectedKey = isUserScope ? displayId.Replace(" [User]", "") : storageKey;
        ViewBag.StorageKey = storageKey;
        ViewBag.DisplayId = displayId;
        ViewBag.DisplayName = displayName;
        ViewBag.HasUserOverride = isUserScope && existing.Any(x => x.RoleName == storageKey);
        ViewBag.AcRecords = userRecords;
        ViewBag.ModuleCatalog = ModuleCatalog;
        return View("~/Views/Admin/AccessControl.cshtml", roleRows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SaveAccessControl(
        string storageKey,
        string scope,
        string key,
        List<string>? viewKeys,
        List<string>? addKeys,
        List<string>? editKeys,
        List<string>? deleteKeys,
        List<string>? printKeys)
    {
        var isUser = string.Equals(scope, "User", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(storageKey) || (!isUser && !ManagedRoles.Contains(storageKey)))
        {
            TempData["Error"] = "Invalid access code target.";
            return RedirectToAction(nameof(AccessControl));
        }

        var vSet = new HashSet<string>(viewKeys ?? new());
        var aSet = new HashSet<string>(addKeys ?? new());
        var eSet = new HashSet<string>(editKeys ?? new());
        var dSet = new HashSet<string>(deleteKeys ?? new());
        var pSet = new HashSet<string>(printKeys ?? new());

        var rows = await _db.RolePermissions.Where(x => x.RoleName == storageKey).ToListAsync();
        foreach (var m in ModuleCatalog)
        {
            var row = rows.FirstOrDefault(x => x.ModuleKey == m.Key);
            if (row is null)
            {
                row = new RolePermission
                {
                    TenantId = _tenant.TenantId,
                    RoleName = storageKey,
                    ModuleKey = m.Key,
                    ModuleTitle = m.Title
                };
                _db.RolePermissions.Add(row);
            }
            row.ModuleTitle = m.Title;
            row.CanView = vSet.Contains(m.Key);
            row.CanAdd = aSet.Contains(m.Key);
            row.CanEdit = eSet.Contains(m.Key);
            row.CanDelete = dSet.Contains(m.Key);
            row.CanPrint = pSet.Contains(m.Key);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = _tenant.BranchId ?? Guid.Empty,
            Module = "Access Control",
            Action = isUser ? "Saved User Override Permissions" : "Updated Role Permissions",
            RefId = storageKey,
            ActorName = _tenant.UserName ?? "admin",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated permissions for {storageKey} ({vSet.Count} items enabled)"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Permissions saved for '{key}' ({scope}).";
        return RedirectToAction(nameof(AccessControl), new { scope, key });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ResetAccessControl(string storageKey, string scope, string key)
    {
        var isUser = string.Equals(scope, "User", StringComparison.OrdinalIgnoreCase);
        var rows = await _db.RolePermissions.Where(x => x.RoleName == storageKey).ToListAsync();

        if (isUser)
        {
            if (rows.Count > 0) _db.RolePermissions.RemoveRange(rows);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"User override removed for '{key}'. Now inherits role permissions.";
        }
        else if (ManagedRoles.Contains(storageKey))
        {
            foreach (var r in rows)
            {
                var d = DefaultPerm(storageKey, r.ModuleKey);
                r.CanView = d.View;
                r.CanAdd = d.Add;
                r.CanEdit = d.Edit;
                r.CanDelete = d.Delete;
                r.CanPrint = d.Print;
            }
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Permissions for role '{storageKey}' reset to default.";
        }
        return RedirectToAction(nameof(AccessControl), new { scope, key });
    }
}

public record BranchMisRow(string BranchCode, string BranchName, int Members, int ActiveLoans, decimal OutstandingPrincipal, decimal SavingsLiability, decimal TotalCollected, decimal Par1Percent);
public record StaffUserRow(Guid Id, string Username, string FullName, string Email, string Role, Guid? BranchId, bool IsActive, string? SignatureBase64);
public record AcTargetRow(string Scope, string Key, string DisplayId, string Name, string Sub);
