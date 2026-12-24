using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Infrastructure.Services.AccountsFinance;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GctlMms.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connStr, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 3);
            }));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.User.RequireUniqueEmail = false;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<ILoanProductService, LoanProductService>();
        services.AddScoped<ILoanApplicationService, LoanApplicationService>();
        services.AddScoped<ILoanDisbursementService, LoanDisbursementService>();
        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<ILoanLifecycleService, LoanLifecycleService>();
        services.AddScoped<ISavingsService, SavingsService>();
        services.AddScoped<IVoucherCoreService, VoucherCoreService>();
        services.AddScoped<ICashBankAccountResolver, CashBankAccountResolver>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<IGeneralLedgerService, GeneralLedgerService>();
        services.AddScoped<ICashBookService, CashBookService>();
        services.AddScoped<ITrialBalanceService, TrialBalanceService>();
        services.AddScoped<IBalanceSheetService, BalanceSheetService>();
        services.AddScoped<IIncomeExpenseService, IncomeExpenseService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IAccountingService, AccountingService>();
        services.AddScoped<IAuditControlService, AuditControlService>();
        services.AddScoped<IGroupLendingService, GroupLendingService>();
        services.AddScoped<IOperationsControlService, OperationsControlService>();

        return services;
    }
}
