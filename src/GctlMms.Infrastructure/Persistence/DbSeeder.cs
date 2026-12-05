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
    }
}
