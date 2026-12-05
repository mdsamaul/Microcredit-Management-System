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

        // 5. Seed Sample Members with Auto Member Portal Accounts (Password: Member@123)
        var anyMembers = await db.Members.IgnoreQueryFilters().AnyAsync(m => m.TenantId == DefaultTenantId);
        if (!anyMembers)
        {
            var ctg = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.TenantId == DefaultTenantId && b.BranchCode == "BR-02");
            var sampleMembers = new[]
            {
                new Member
                {
                    TenantId = DefaultTenantId,
                    BranchId = dhakaBranch.Id,
                    MemberCode = "MEM-DH-1001",
                    FullName = "Fatema Begum",
                    FullNameBn = "ফাতেমা বেগম",
                    FatherOrSpouseName = "Abdul Karim",
                    DateOfBirth = new DateOnly(1988, 5, 14),
                    Gender = "Female",
                    Occupation = "Tailoring",
                    MonthlyIncome = 22000m,
                    Phone = "01712-100101",
                    PresentAddress = "House 12, Mirpur-10, Dhaka",
                    PermanentAddress = "Village Sonargaon, Narayanganj",
                    NidNumber = "19882610459128341",
                    NidVerified = true,
                    NidDocName = "nid_mem_dh_1001.jpg",
                    RegistrationDate = new DateOnly(2025, 3, 14),
                    VerificationStatus = KycVerificationStatus.Verified,
                    VerificationRemarks = "NID & home address verified by field officer.",
                    Status = MemberStatus.Active,
                    PortalUsername = "mem-dh-1001",
                    Nominee = new MemberNominee
                    {
                        TenantId = DefaultTenantId,
                        FullName = "Abdul Karim",
                        Relation = "Spouse",
                        NidNumber = "19822610459128000",
                        Phone = "01712-100102",
                        SharePercent = 100m,
                        Address = "House 12, Mirpur-10, Dhaka"
                    }
                },
                new Member
                {
                    TenantId = DefaultTenantId,
                    BranchId = ctg.Id,
                    MemberCode = "MEM-CT-1002",
                    FullName = "Jahangir Alam",
                    FullNameBn = "জাহাঙ্গীর আলম",
                    FatherOrSpouseName = "Md. Ismail",
                    DateOfBirth = new DateOnly(1983, 8, 22),
                    Gender = "Male",
                    Occupation = "Grocery Shop",
                    MonthlyIncome = 35000m,
                    Phone = "01819-200201",
                    PresentAddress = "Agrabad C/A, Chattogram",
                    PermanentAddress = "Patiya, Chattogram",
                    NidNumber = "19832610884321098",
                    NidVerified = true,
                    NidDocName = "nid_mem_ct_1002.jpg",
                    RegistrationDate = new DateOnly(2025, 5, 2),
                    VerificationStatus = KycVerificationStatus.Verified,
                    VerificationRemarks = "Shop inspection completed.",
                    Status = MemberStatus.Active,
                    PortalUsername = "mem-ct-1002",
                    Nominee = new MemberNominee
                    {
                        TenantId = DefaultTenantId,
                        FullName = "Salma Khatun",
                        Relation = "Spouse",
                        NidNumber = "19892610884321111",
                        Phone = "01819-200202",
                        SharePercent = 100m,
                        Address = "Agrabad C/A, Chattogram"
                    }
                }
            };

            db.Members.AddRange(sampleMembers);
            await db.SaveChangesAsync();

            foreach (var m in sampleMembers)
            {
                var portalUser = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    TenantId = DefaultTenantId,
                    BranchId = m.BranchId,
                    MemberId = m.Id,
                    UserName = m.PortalUsername,
                    FullName = m.FullName,
                    FullNameBn = m.FullNameBn,
                    PhoneNumber = m.Phone,
                    EmailConfirmed = true,
                    IsActive = true
                };
                var res = await userManager.CreateAsync(portalUser, "Member@123");
                if (res.Succeeded)
                {
                    await userManager.AddToRoleAsync(portalUser, AppRoles.Member);
                    m.PortalUserId = portalUser.Id;
                }
            }
            await db.SaveChangesAsync();
        }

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
    }
}
