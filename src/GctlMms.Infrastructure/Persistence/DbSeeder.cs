using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Persistence;

public static class DbSeeder
{
    public static readonly Guid DefaultTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static async Task SeedAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        await db.Database.MigrateAsync();

        // 1. Seed Roles
        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    Description = $"{roleName} role for GCTL MMS"
                });
            }
        }

        // 2. Seed Default Tenant (Multi-Tenant Root)
        var tenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == DefaultTenantId);
        if (tenant is null)
        {
            tenant = new Tenant
            {
                Id = DefaultTenantId,
                Code = "GCTL",
                NameEn = "GCTL Microcredit Management System",
                NameBn = "জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম",
                ShortName = "GCTL MMS",
                MraLicenseNumber = "MRA-GCTL-00482-2026",
                Address = "House 42, Road 7, Dhanmondi, Dhaka-1209, Bangladesh",
                Phone = "+880 2-9614520",
                CurrencyCode = "BDT",
                CurrencySymbol = "৳",
                FiscalYear = "FY 2026-27",
                IsActive = true
            };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        // 3. Seed Default Branches
        var existingBranches = await db.Branches.IgnoreQueryFilters()
            .Where(b => b.TenantId == DefaultTenantId)
            .ToListAsync();

        Branch dhakaBranch;
        if (existingBranches.Count == 0)
        {
            dhakaBranch = new Branch
            {
                TenantId = DefaultTenantId,
                BranchCode = "BR-01",
                ShortCode = "DH",
                NameEn = "Dhaka Main Branch",
                NameBn = "ঢাকা প্রধান শাখা",
                Address = "Mirpur-10, Dhaka",
                Phone = "01711-000101",
                ManagerName = "Mahmudul Hasan",
                OpenedDate = new DateOnly(2022, 1, 15),
                IsActive = true
            };
            var ctgBranch = new Branch
            {
                TenantId = DefaultTenantId,
                BranchCode = "BR-02",
                ShortCode = "CT",
                NameEn = "Chattogram Branch",
                NameBn = "চট্টগ্রাম শাখা",
                Address = "Agrabad C/A, Chattogram",
                Phone = "01711-000102",
                ManagerName = "Farhana Akter",
                OpenedDate = new DateOnly(2023, 3, 1),
                IsActive = true
            };
            var sylBranch = new Branch
            {
                TenantId = DefaultTenantId,
                BranchCode = "BR-03",
                ShortCode = "SY",
                NameEn = "Sylhet Branch",
                NameBn = "সিলেট শাখা",
                Address = "Zindabazar, Sylhet",
                Phone = "01711-000103",
                ManagerName = "Nusrat Jahan",
                OpenedDate = new DateOnly(2024, 6, 10),
                IsActive = true
            };
            db.Branches.AddRange(dhakaBranch, ctgBranch, sylBranch);
            await db.SaveChangesAsync();
        }
        else
        {
            dhakaBranch = existingBranches.First(b => b.BranchCode == "BR-01");
        }

        // 4. Seed Default Staff Accounts (Password: Mms@1234)
        var defaultUsers = new (string Username, string FullName, string Email, string Role, Guid? BranchId)[]
        {
            ("admin", "Rafiqul Alam", "admin@gctlmms.com", AppRoles.Admin, null),
            ("manager", "Mahmudul Hasan", "manager@gctlmms.com", AppRoles.Manager, null),
            ("accountant", "Shamsun Nahar", "accounts@gctlmms.com", AppRoles.Accountant, null),
            ("loanofficer", "Tariqul Islam", "loanofficer@gctlmms.com", AppRoles.LoanOfficer, dhakaBranch.Id),
            ("cashier", "Kamrul Hasan", "cashier@gctlmms.com", AppRoles.Cashier, dhakaBranch.Id),
        };

        foreach (var u in defaultUsers)
        {
            var existing = await userManager.FindByNameAsync(u.Username);
            if (existing is null)
            {
                var user = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    TenantId = DefaultTenantId,
                    BranchId = u.BranchId,
                    UserName = u.Username,
                    Email = u.Email,
                    EmailConfirmed = true,
                    FullName = u.FullName,
                    IsActive = true
                };
                var res = await userManager.CreateAsync(user, "Mms@1234");
                if (res.Succeeded)
                {
                    await userManager.AddToRoleAsync(user, u.Role);
                }
            }
        }

        // 5. No Demo Members seeded — all members, loans, collections, savings & vouchers come strictly from live MS SQL CRUD!

        // 6. Seed Default Loan Products
        var anyProducts = await db.LoanProducts.IgnoreQueryFilters().AnyAsync(p => p.TenantId == DefaultTenantId);
        if (!anyProducts)
        {
            db.LoanProducts.AddRange(
                new LoanProduct
                {
                    TenantId = DefaultTenantId,
                    Code = "LP-GEN",
                    NameEn = "General Microcredit",
                    NameBn = "সাধারণ ক্ষুদ্রঋণ",
                    MinAmount = 5000m,
                    MaxAmount = 100000m,
                    DefaultInterestRate = 24.0m,
                    DefaultInterestMethod = InterestMethod.Declining,
                    DefaultRepaymentMethod = RepaymentMethod.Emi,
                    DefaultFrequency = InstallmentFrequency.Weekly,
                    DefaultInstallments = 45,
                    ProcessingFeePercent = 1.0m,
                    IsActive = true
                },
                new LoanProduct
                {
                    TenantId = DefaultTenantId,
                    Code = "LP-SME",
                    NameEn = "SME Business Loan",
                    NameBn = "এসএমই ব্যবসা ঋণ",
                    MinAmount = 50000m,
                    MaxAmount = 500000m,
                    DefaultInterestRate = 18.0m,
                    DefaultInterestMethod = InterestMethod.Declining,
                    DefaultRepaymentMethod = RepaymentMethod.Emi,
                    DefaultFrequency = InstallmentFrequency.Monthly,
                    DefaultInstallments = 12,
                    ProcessingFeePercent = 1.5m,
                    IsActive = true
                },
                new LoanProduct
                {
                    TenantId = DefaultTenantId,
                    Code = "LP-AGR",
                    NameEn = "Agriculture & Livestock",
                    NameBn = "কৃষি ও প্রাণিসম্পদ ঋণ",
                    MinAmount = 10000m,
                    MaxAmount = 200000m,
                    DefaultInterestRate = 15.0m,
                    DefaultInterestMethod = InterestMethod.Flat,
                    DefaultRepaymentMethod = RepaymentMethod.EqualPrincipal,
                    DefaultFrequency = InstallmentFrequency.Monthly,
                    DefaultInstallments = 12,
                    ProcessingFeePercent = 0.5m,
                    IsActive = true
                },
                new LoanProduct
                {
                    TenantId = DefaultTenantId,
                    Code = "LP-EMG",
                    NameEn = "Emergency Zero-Interest",
                    NameBn = "জরুরি সুদমুক্ত ঋণ",
                    MinAmount = 2000m,
                    MaxAmount = 30000m,
                    DefaultInterestRate = 0.0m,
                    DefaultInterestMethod = InterestMethod.Flat,
                    DefaultRepaymentMethod = RepaymentMethod.EqualPrincipal,
                    DefaultFrequency = InstallmentFrequency.Weekly,
                    DefaultInstallments = 20,
                    ProcessingFeePercent = 0.0m,
                    IsActive = true
                }
            );
            await db.SaveChangesAsync();
        }

        // 7. Seed Standard Microcredit Chart of Accounts (COA)
        var anyCoa = await db.ChartOfAccounts.IgnoreQueryFilters().AnyAsync(c => c.TenantId == DefaultTenantId);
        if (!anyCoa)
        {
            var coaList = new[]
            {
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "হাতে নগদ", Category = AccountCategory.Asset, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংকে নগদ", Category = AccountCategory.Asset, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio Receivable", NameBn = "প্রাপ্য ঋণ পোর্টফোলিও", Category = AccountCategory.Asset, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings Liability", NameBn = "সদস্য সঞ্চয় দায়", Category = AccountCategory.Liability, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "প্রাতিষ্ঠানিক মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "3020", NameEn = "Retained Earnings", NameBn = "অবণ্টিত মুনাফা", Category = AccountCategory.Equity, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", NameBn = "ঋণের সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "4020", NameEn = "Loan Processing Fee Income", NameBn = "ঋণ প্রসেসিং ফি আয়", Category = AccountCategory.Income, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "4030", NameEn = "Overdue Penalty Income", NameBn = "খেলাপি জরিমানা আয়", Category = AccountCategory.Income, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "5010", NameEn = "Staff Salary Expense", NameBn = "কর্মী বেতন ব্যয়", Category = AccountCategory.Expense, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "5020", NameEn = "Office Rent & Utilities", NameBn = "অফিস ভাড়া ও ইউটিলিটি", Category = AccountCategory.Expense, IsSystemAccount = true },
                new ChartOfAccount { TenantId = DefaultTenantId, AccountCode = "5030", NameEn = "Savings Interest Expense", NameBn = "সঞ্চয় সুদ ব্যয়", Category = AccountCategory.Expense, IsSystemAccount = true }
            };
            db.ChartOfAccounts.AddRange(coaList);
            await db.SaveChangesAsync();
        }

        // 8. Reconcile Opening Savings Liability (2010) in GL if no 2010 voucher lines exist yet
        var cash1010 = await db.ChartOfAccounts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.TenantId == DefaultTenantId && c.AccountCode == "1010");
        var sav2010 = await db.ChartOfAccounts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.TenantId == DefaultTenantId && c.AccountCode == "2010");
        if (cash1010 is not null && sav2010 is not null)
        {
            var has2010Lines = await db.VoucherLines.IgnoreQueryFilters().AnyAsync(v => v.AccountId == sav2010.Id);
            if (!has2010Lines)
            {
                var savByBranch = await db.SavingsAccounts.IgnoreQueryFilters()
                    .Where(s => s.TenantId == DefaultTenantId && s.Balance > 0m)
                    .GroupBy(s => s.BranchId)
                    .Select(g => new { BranchId = g.Key, Total = g.Sum(x => x.Balance) })
                    .ToListAsync();

                int vSeq = 1;
                foreach (var b in savByBranch)
                {
                    var vNo = $"OP-SAV-{vSeq++:D3}";
                    while (await db.Vouchers.IgnoreQueryFilters().AnyAsync(v => v.VoucherNo == vNo))
                    {
                        vNo = $"OP-SAV-{vSeq++:D3}";
                    }
                    db.Vouchers.Add(new Voucher
                    {
                        TenantId = DefaultTenantId,
                        BranchId = b.BranchId,
                        VoucherNo = vNo,
                        VoucherType = VoucherType.RV,
                        PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
                        Narration = "Opening Member Savings Liability Reconciliation (COA 2010)",
                        TotalDebit = b.Total,
                        TotalCredit = b.Total,
                        Status = VoucherStatus.Posted,
                        PostedBy = "system",
                        Lines = new List<VoucherLine>
                        {
                            new() { TenantId = DefaultTenantId, AccountId = cash1010.Id, Debit = b.Total, Credit = 0m, Memo = "Opening savings cash balance" },
                            new() { TenantId = DefaultTenantId, AccountId = sav2010.Id, Debit = 0m, Credit = b.Total, Memo = "Opening member savings liability (2010)" }
                        }
                    });
                }
                if (savByBranch.Count > 0) await db.SaveChangesAsync();
            }
        }

        // Seed default role permissions idempotently for all active tenants (including DefaultTenantId)
        var activeTenantIds = await db.Tenants
            .IgnoreQueryFilters()
            .Where(t => t.IsActive)
            .Select(t => t.Id)
            .ToListAsync();

        if (!activeTenantIds.Contains(DefaultTenantId))
            activeTenantIds.Insert(0, DefaultTenantId);

        foreach (var tid in activeTenantIds)
        {
            await RolePermissionCatalog.EnsureDefaultRolePermissionsAsync(db, tid);
        }
    }
}
