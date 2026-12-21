using System.Linq.Expressions;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Common;
using GctlMms.Domain.Entities;
using GctlMms.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberNominee> MemberNominees => Set<MemberNominee>();
    public DbSet<LoanProduct> LoanProducts => Set<LoanProduct>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<LoanScheduleItem> LoanScheduleItems => Set<LoanScheduleItem>();
    public DbSet<LoanApprovalHistory> LoanApprovalHistories => Set<LoanApprovalHistory>();
    public DbSet<LoanCollection> LoanCollections => Set<LoanCollection>();
    public DbSet<LoanRescheduleRequest> LoanRescheduleRequests => Set<LoanRescheduleRequest>();
    public DbSet<LoanWriteOffRequest> LoanWriteOffRequests => Set<LoanWriteOffRequest>();
    public DbSet<LoanSettlement> LoanSettlements => Set<LoanSettlement>();
    public DbSet<RecoveryCase> RecoveryCases => Set<RecoveryCase>();
    public DbSet<SavingsAccount> SavingsAccounts => Set<SavingsAccount>();
    public DbSet<SavingsTransaction> SavingsTransactions => Set<SavingsTransaction>();
    public DbSet<SavingsWithdrawalRequest> SavingsWithdrawalRequests => Set<SavingsWithdrawalRequest>();
    public DbSet<SavingsInterestRun> SavingsInterestRuns => Set<SavingsInterestRun>();
    public DbSet<ChartOfAccount> ChartOfAccounts => Set<ChartOfAccount>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<VoucherLine> VoucherLines => Set<VoucherLine>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AuditExceptionReview> AuditExceptionReviews => Set<AuditExceptionReview>();
    public DbSet<Samity> Samities => Set<Samity>();
    public DbSet<SamityMember> SamityMembers => Set<SamityMember>();
    public DbSet<GroupLoanApplication> GroupLoanApplications => Set<GroupLoanApplication>();
    public DbSet<GroupLoanMemberAllocation> GroupLoanMemberAllocations => Set<GroupLoanMemberAllocation>();
    public DbSet<GroupLoanApprovalHistory> GroupLoanApprovalHistories => Set<GroupLoanApprovalHistory>();
    public DbSet<SmsReminderLog> SmsReminderLogs => Set<SmsReminderLog>();
    public DbSet<CashHandover> CashHandovers => Set<CashHandover>();
    public DbSet<CashHandoverHistory> CashHandoverHistories => Set<CashHandoverHistory>();
    public DbSet<BranchDayEndClose> BranchDayEndCloses => Set<BranchDayEndClose>();
    public DbSet<BranchDayEndHistory> BranchDayEndHistories => Set<BranchDayEndHistory>();
    public DbSet<LoanProvisionConfig> LoanProvisionConfigs => Set<LoanProvisionConfig>();
    public DbSet<LoanProvisionRun> LoanProvisionRuns => Set<LoanProvisionRun>();
    public DbSet<LoanProvisionDetail> LoanProvisionDetails => Set<LoanProvisionDetail>();
    public DbSet<OfficerPerformanceTarget> OfficerPerformanceTargets => Set<OfficerPerformanceTarget>();
    public DbSet<OfficerTargetHistory> OfficerTargetHistories => Set<OfficerTargetHistory>();
    public DbSet<OfficerPerformanceSnapshot> OfficerPerformanceSnapshots => Set<OfficerPerformanceSnapshot>();
    public DbSet<SystemBackupLog> SystemBackupLogs => Set<SystemBackupLog>();
    public DbSet<SystemRestoreLog> SystemRestoreLogs => Set<SystemRestoreLog>();
    public DbSet<DataIntegrityCheckLog> DataIntegrityCheckLogs => Set<DataIntegrityCheckLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Tenant Configuration
        builder.Entity<Tenant>(e =>
        {
            e.ToTable("Tenants");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
            e.Property(x => x.NameBn).HasMaxLength(200).IsRequired();
            e.Property(x => x.ShortName).HasMaxLength(50).IsRequired();
            e.Property(x => x.MraLicenseNumber).HasMaxLength(80);
            e.Property(x => x.CurrencyCode).HasMaxLength(10);
            e.Property(x => x.CurrencySymbol).HasMaxLength(10);
            e.Property(x => x.FiscalYear).HasMaxLength(20);
            e.Property(x => x.CashGlAccountCode).HasMaxLength(20);
            e.Property(x => x.CashShortageGlAccountCode).HasMaxLength(20);
            e.Property(x => x.CashExcessGlAccountCode).HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        // Branch Configuration
        builder.Entity<Branch>(e =>
        {
            e.ToTable("Branches");
            e.HasKey(x => x.Id);
            e.Property(x => x.BranchCode).HasMaxLength(20).IsRequired();
            e.Property(x => x.ShortCode).HasMaxLength(10).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(160).IsRequired();
            e.Property(x => x.NameBn).HasMaxLength(160).IsRequired();
            e.Property(x => x.Address).HasMaxLength(300).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(40).IsRequired();
            e.Property(x => x.ManagerName).HasMaxLength(120).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.BranchCode }).IsUnique();
            e.HasOne(x => x.Tenant)
                .WithMany(t => t.Branches)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AuditLog Configuration
        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Module).HasMaxLength(80).IsRequired();
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.RefId).HasMaxLength(64);
            e.Property(x => x.ActorName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ActorRole).HasMaxLength(50).IsRequired();
            e.Property(x => x.Details).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.TimestampUtc });
        });

        // Member Configuration
        builder.Entity<Member>(e =>
        {
            e.ToTable("Members");
            e.HasKey(x => x.Id);
            e.Property(x => x.MemberCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            e.Property(x => x.FullNameBn).HasMaxLength(160);
            e.Property(x => x.FatherOrSpouseName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Gender).HasMaxLength(20).IsRequired();
            e.Property(x => x.Occupation).HasMaxLength(120).IsRequired();
            e.Property(x => x.MonthlyIncome).HasPrecision(18, 2);
            e.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.PresentAddress).HasMaxLength(350).IsRequired();
            e.Property(x => x.PermanentAddress).HasMaxLength(350).IsRequired();
            e.Property(x => x.NidNumber).HasMaxLength(32).IsRequired();
            e.Property(x => x.NidDocName).HasMaxLength(200);
            e.Property(x => x.VerificationRemarks).HasMaxLength(500);
            e.Property(x => x.PortalUsername).HasMaxLength(64);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.MemberCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.NidNumber });

            e.HasOne(x => x.Branch)
                .WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MemberNominee Configuration (1-to-1 with Member)
        builder.Entity<MemberNominee>(e =>
        {
            e.ToTable("MemberNominees");
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Relation).HasMaxLength(60).IsRequired();
            e.Property(x => x.NidNumber).HasMaxLength(32).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            e.Property(x => x.SharePercent).HasPrecision(5, 2);
            e.Property(x => x.Address).HasMaxLength(350);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.MemberId }).IsUnique();
            e.HasOne(x => x.Member)
                .WithOne(m => m.Nominee)
                .HasForeignKey<MemberNominee>(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // LoanProduct Configuration
        builder.Entity<LoanProduct>(e =>
        {
            e.ToTable("LoanProducts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(160).IsRequired();
            e.Property(x => x.NameBn).HasMaxLength(160).IsRequired();
            e.Property(x => x.MinAmount).HasPrecision(18, 2);
            e.Property(x => x.MaxAmount).HasPrecision(18, 2);
            e.Property(x => x.DefaultInterestRate).HasPrecision(6, 2);
            e.Property(x => x.ProcessingFeePercent).HasPrecision(6, 2);
            e.Property(x => x.InsurancePercent).HasPrecision(6, 2);
            e.Property(x => x.GroupMaxAmount).HasPrecision(18, 2);
            e.Property(x => x.MinSavingsPercent).HasPrecision(5, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        // Loan Configuration
        builder.Entity<Loan>(e =>
        {
            e.ToTable("Loans");
            e.HasKey(x => x.Id);
            e.Property(x => x.LoanCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Purpose).HasMaxLength(350).IsRequired();
            e.Property(x => x.RequestedAmount).HasPrecision(18, 2);
            e.Property(x => x.RecommendedAmount).HasPrecision(18, 2);
            e.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            e.Property(x => x.ProcessingFee).HasPrecision(18, 2);
            e.Property(x => x.OtherDeductions).HasPrecision(18, 2);
            e.Property(x => x.NetDisbursedAmount).HasPrecision(18, 2);
            e.Property(x => x.AnnualInterestRate).HasPrecision(6, 2);
            e.Property(x => x.EarlyClosureRebate).HasPrecision(18, 2);
            e.Property(x => x.GuarantorContact).HasMaxLength(80);
            e.Property(x => x.FieldRemarks).HasMaxLength(500);
            e.Property(x => x.ApprovalRemarks).HasMaxLength(500);
            e.Property(x => x.DisbursementMethod).HasMaxLength(30);
            e.Property(x => x.CreatedByUserId).HasMaxLength(64);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.LoanCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.MemberId });
            e.HasIndex(x => new { x.TenantId, x.MemberId, x.LoanProductId })
                .HasDatabaseName("IX_Loans_TenantId_MemberId_LoanProductId_Pending")
                .IsUnique()
                .HasFilter("[Status] IN (0, 3)");

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.LoanProduct).WithMany().HasForeignKey(x => x.LoanProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Samity).WithMany().HasForeignKey(x => x.SamityId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.GroupLoanApplication).WithMany().HasForeignKey(x => x.GroupLoanApplicationId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.TenantId, x.GroupLoanApplicationId });
        });

        // LoanRescheduleRequest Configuration
        builder.Entity<LoanRescheduleRequest>(e =>
        {
            e.ToTable("LoanRescheduleRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.PreviousOutstandingPrincipal).HasPrecision(18, 2);
            e.Property(x => x.PreviousOutstandingInterest).HasPrecision(18, 2);
            e.Property(x => x.ProposedPrincipalTotal).HasPrecision(18, 2);
            e.Property(x => x.ProposedInterestTotal).HasPrecision(18, 2);
            e.Property(x => x.RequestedByUserId).HasMaxLength(64);
            e.Property(x => x.RequestedByName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ReviewedByUserId).HasMaxLength(64);
            e.Property(x => x.ReviewedByName).HasMaxLength(120);
            e.Property(x => x.ReviewRemarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.RequestCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.LoanId })
                .HasDatabaseName("IX_LoanRescheduleRequests_TenantId_LoanId_Pending")
                .IsUnique()
                .HasFilter("[Status] = 0");

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // LoanWriteOffRequest Configuration
        builder.Entity<LoanWriteOffRequest>(e =>
        {
            e.ToTable("LoanWriteOffRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.OutstandingPrincipal).HasPrecision(18, 2);
            e.Property(x => x.OutstandingInterest).HasPrecision(18, 2);
            e.Property(x => x.OverduePenalty).HasPrecision(18, 2);
            e.Property(x => x.TotalOutstanding).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RequestedByUserId).HasMaxLength(64);
            e.Property(x => x.RequestedByName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ApprovedByUserId).HasMaxLength(64);
            e.Property(x => x.ApprovedByName).HasMaxLength(120);
            e.Property(x => x.ApprovalRemarks).HasMaxLength(500);
            e.Property(x => x.VoucherNo).HasMaxLength(40);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.RequestCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.LoanId })
                .HasDatabaseName("IX_LoanWriteOffRequests_TenantId_LoanId_Pending")
                .IsUnique()
                .HasFilter("[Status] = 0");

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // LoanSettlement Configuration
        builder.Entity<LoanSettlement>(e =>
        {
            e.ToTable("LoanSettlements");
            e.HasKey(x => x.Id);
            e.Property(x => x.SettlementCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.SettlementType).HasMaxLength(20).IsRequired();
            e.Property(x => x.OutstandingPrincipal).HasPrecision(18, 2);
            e.Property(x => x.OutstandingInterest).HasPrecision(18, 2);
            e.Property(x => x.OverduePenalty).HasPrecision(18, 2);
            e.Property(x => x.Charges).HasPrecision(18, 2);
            e.Property(x => x.RebateAmount).HasPrecision(18, 2);
            e.Property(x => x.PrincipalPaid).HasPrecision(18, 2);
            e.Property(x => x.InterestPaid).HasPrecision(18, 2);
            e.Property(x => x.PenaltyPaid).HasPrecision(18, 2);
            e.Property(x => x.ChargesPaid).HasPrecision(18, 2);
            e.Property(x => x.TotalPaid).HasPrecision(18, 2);
            e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
            e.Property(x => x.ReferenceNo).HasMaxLength(80);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.VoucherNo).HasMaxLength(40);
            e.Property(x => x.ReceiptNo).HasMaxLength(40);
            e.Property(x => x.CreatedByName).HasMaxLength(120).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.SettlementCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.SettlementDate });
            e.HasIndex(x => new { x.TenantId, x.LoanId });

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // LoanScheduleItem Configuration
        builder.Entity<LoanScheduleItem>(e =>
        {
            e.ToTable("LoanScheduleItems");
            e.HasKey(x => x.Id);
            e.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.PrincipalDue).HasPrecision(18, 2);
            e.Property(x => x.InterestDue).HasPrecision(18, 2);
            e.Property(x => x.TotalDue).HasPrecision(18, 2);
            e.Property(x => x.ClosingBalance).HasPrecision(18, 2);
            e.Property(x => x.PrincipalPaid).HasPrecision(18, 2);
            e.Property(x => x.InterestPaid).HasPrecision(18, 2);
            e.Property(x => x.PenaltyPaid).HasPrecision(18, 2);
            e.Property(x => x.TotalPaid).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.LoanId, x.InstallmentNo }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.DueDate, x.Status });
            e.HasOne(x => x.Loan).WithMany(l => l.ScheduleItems).HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Cascade);
        });

        // LoanApprovalHistory Configuration
        builder.Entity<LoanApprovalHistory>(e =>
        {
            e.ToTable("LoanApprovalHistories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Stage).HasMaxLength(40).IsRequired();
            e.Property(x => x.ActorName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ActorRole).HasMaxLength(50).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.LoanId, x.TimestampUtc });
            e.HasOne(x => x.Loan).WithMany(l => l.ApprovalHistory).HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Cascade);
        });

        // LoanCollection Configuration (Immutable Receipt Ledger)
        builder.Entity<LoanCollection>(e =>
        {
            e.ToTable("LoanCollections");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceiptNo).HasMaxLength(32).IsRequired();
            e.Property(x => x.PrincipalPaid).HasPrecision(18, 2);
            e.Property(x => x.InterestPaid).HasPrecision(18, 2);
            e.Property(x => x.PenaltyPaid).HasPrecision(18, 2);
            e.Property(x => x.TotalPaid).HasPrecision(18, 2);
            e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
            e.Property(x => x.CollectorName).HasMaxLength(120).IsRequired();
            e.Property(x => x.VerifiedBy).HasMaxLength(120);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.ReferenceNo).HasMaxLength(64);
            e.Property(x => x.ReversalReason).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.ReceiptNo }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.CollectionDate });
            e.HasIndex(x => new { x.TenantId, x.LoanId });
            e.HasIndex(x => new { x.TenantId, x.MemberId });

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // RecoveryCase Configuration
        builder.Entity<RecoveryCase>(e =>
        {
            e.ToTable("RecoveryCases");
            e.HasKey(x => x.Id);
            e.Property(x => x.CaseCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.PromisedAmount).HasPrecision(18, 2);
            e.Property(x => x.OfficerName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.CaseCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Stage });

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // SavingsAccount Configuration (Liability COA 2010, RowVersion Concurrency)
        builder.Entity<SavingsAccount>(e =>
        {
            e.ToTable("SavingsAccounts");
            e.HasKey(x => x.Id);
            e.Property(x => x.AccountNo).HasMaxLength(32).IsRequired();
            e.Property(x => x.Balance).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.AccountNo }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.MemberId });

            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // SavingsTransaction Configuration
        builder.Entity<SavingsTransaction>(e =>
        {
            e.ToTable("SavingsTransactions");
            e.HasKey(x => x.Id);
            e.Property(x => x.RefNo).HasMaxLength(32).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 2);
            e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
            e.Property(x => x.PerformedBy).HasMaxLength(120).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.RefNo }).IsUnique();
            e.HasIndex(x => new { x.SavingsAccountId, x.TransactionDate });

            e.HasOne(x => x.SavingsAccount).WithMany(a => a.Transactions).HasForeignKey(x => x.SavingsAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // SavingsWithdrawalRequest Configuration (2-Step Approval)
        builder.Entity<SavingsWithdrawalRequest>(e =>
        {
            e.ToTable("SavingsWithdrawalRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.RequestedBy).HasMaxLength(120).IsRequired();
            e.Property(x => x.ApprovedBy).HasMaxLength(120);
            e.Property(x => x.DisbursedBy).HasMaxLength(120);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.RequestCode }).IsUnique();
            e.HasOne(x => x.SavingsAccount).WithMany().HasForeignKey(x => x.SavingsAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // SavingsInterestRun Configuration
        builder.Entity<SavingsInterestRun>(e =>
        {
            e.ToTable("SavingsInterestRuns");
            e.HasKey(x => x.Id);
            e.Property(x => x.RunCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.AnnualRatePercent).HasPrecision(6, 2);
            e.Property(x => x.TotalInterestPosted).HasPrecision(18, 2);
            e.Property(x => x.PostedBy).HasMaxLength(120).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.RunCode }).IsUnique();
        });

        // ChartOfAccount Configuration
        builder.Entity<ChartOfAccount>(e =>
        {
            e.ToTable("ChartOfAccounts");
            e.HasKey(x => x.Id);
            e.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(160).IsRequired();
            e.Property(x => x.NameBn).HasMaxLength(160).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.AccountCode }).IsUnique();
        });

        // Voucher Configuration (Immutable Double-Entry Ledger)
        builder.Entity<Voucher>(e =>
        {
            e.ToTable("Vouchers");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNo).HasMaxLength(32).IsRequired();
            e.Property(x => x.Narration).HasMaxLength(500).IsRequired();
            e.Property(x => x.ReferenceNo).HasMaxLength(64);
            e.Property(x => x.TotalDebit).HasPrecision(18, 2);
            e.Property(x => x.TotalCredit).HasPrecision(18, 2);
            e.Property(x => x.PostedBy).HasMaxLength(120).IsRequired();
            e.Property(x => x.ReversalReason).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.VoucherNo }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.PostingDate });
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        // VoucherLine Configuration
        builder.Entity<VoucherLine>(e =>
        {
            e.ToTable("VoucherLines");
            e.HasKey(x => x.Id);
            e.Property(x => x.Debit).HasPrecision(18, 2);
            e.Property(x => x.Credit).HasPrecision(18, 2);
            e.Property(x => x.Memo).HasMaxLength(300);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.AccountId, x.VoucherId });
            e.HasOne(x => x.Voucher).WithMany(v => v.Lines).HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Account).WithMany(a => a.VoucherLines).HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });

        // BankAccount Configuration (Persisted Bank Subledger)
        builder.Entity<BankAccount>(e =>
        {
            e.ToTable("BankAccounts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.BankName).HasMaxLength(150).IsRequired();
            e.Property(x => x.AccountNo).HasMaxLength(64).IsRequired();
            e.Property(x => x.BranchSub).HasMaxLength(150).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => new { x.TenantId, x.AccountNo }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ChartOfAccount).WithMany().HasForeignKey(x => x.ChartOfAccountId).OnDelete(DeleteBehavior.Restrict);
        });

        // BankTransaction Configuration (Bank Subledger Journal)
        builder.Entity<BankTransaction>(e =>
        {
            e.ToTable("BankTransactions");
            e.HasKey(x => x.Id);
            e.Property(x => x.TxType).HasMaxLength(32).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(400).IsRequired();
            e.Property(x => x.Debit).HasPrecision(18, 2);
            e.Property(x => x.Credit).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasIndex(x => new { x.TenantId, x.BankAccountId, x.PostingDate });
            e.HasIndex(x => new { x.TenantId, x.VoucherId });
            e.HasOne(x => x.BankAccount).WithMany(b => b.Transactions).HasForeignKey(x => x.BankAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Voucher).WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CounterpartyBankAccount).WithMany().HasForeignKey(x => x.CounterpartyBankAccountId).OnDelete(DeleteBehavior.NoAction);
        });

        // RolePermission Configuration
        builder.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.RoleName).HasMaxLength(64).IsRequired();
            e.Property(x => x.ModuleKey).HasMaxLength(64).IsRequired();
            e.Property(x => x.ModuleTitle).HasMaxLength(120).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.RoleName, x.ModuleKey }).IsUnique();
        });

        builder.Entity<AuditExceptionReview>(e =>
        {
            e.ToTable("AuditExceptionReviews");
            e.HasKey(x => x.Id);
            e.Property(x => x.ExceptionKey).HasMaxLength(120).IsRequired();
            e.Property(x => x.ExceptionType).HasMaxLength(64).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(16).IsRequired();
            e.Property(x => x.RefId).HasMaxLength(64);
            e.Property(x => x.FlaggedActor).HasMaxLength(120);
            e.Property(x => x.Summary).HasMaxLength(500).IsRequired();
            e.Property(x => x.ReviewedBy).HasMaxLength(120);
            e.Property(x => x.ReviewNotes).HasMaxLength(1000);
            e.Property(x => x.ResolutionHistory).HasMaxLength(4000);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.ExceptionKey }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => new { x.TenantId, x.Status, x.BranchId });
        });

        builder.Entity<Samity>(e =>
        {
            e.ToTable("Samities");
            e.HasKey(x => x.Id);
            e.Property(x => x.SamityCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.CenterName).HasMaxLength(160).IsRequired();
            e.Property(x => x.FieldOfficerName).HasMaxLength(120);
            e.Property(x => x.MeetingDay).HasMaxLength(20);
            e.Property(x => x.MeetingTime).HasMaxLength(16);
            e.Property(x => x.MeetingLocation).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.VerificationRemarks).HasMaxLength(400);
            e.Property(x => x.CreatedByUserId).HasMaxLength(64);
            e.Property(x => x.VerifiedByUserId).HasMaxLength(64);
            e.Property(x => x.VerifiedByName).HasMaxLength(120);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.SamityCode }).IsUnique();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.LeaderMember).WithMany().HasForeignKey(x => x.LeaderMemberId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.AssistantLeaderMember).WithMany().HasForeignKey(x => x.AssistantLeaderMemberId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<SamityMember>(e =>
        {
            e.ToTable("SamityMembers");
            e.HasKey(x => x.Id);
            e.Property(x => x.WithdrawalReason).HasMaxLength(300);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.SamityId, x.MemberId });
            e.HasIndex(x => new { x.TenantId, x.MemberId })
                .HasDatabaseName("IX_SamityMembers_TenantId_MemberId_Active")
                .IsUnique()
                .HasFilter("[IsActive] = 1 AND [IsDeleted] = 0");
            e.HasOne(x => x.Samity).WithMany(s => s.Members).HasForeignKey(x => x.SamityId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<GroupLoanApplication>(e =>
        {
            e.ToTable("GroupLoanApplications");
            e.HasKey(x => x.Id);
            e.Property(x => x.ApplicationCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Purpose).HasMaxLength(350).IsRequired();
            e.Property(x => x.RequestedAmount).HasPrecision(18, 2);
            e.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            e.Property(x => x.AnnualInterestRate).HasPrecision(6, 2);
            e.Property(x => x.MonthEndRule).HasMaxLength(16);
            e.Property(x => x.DisbursementMethod).HasMaxLength(30);
            e.Property(x => x.CreatedByUserId).HasMaxLength(64);
            e.Property(x => x.CreatedByName).HasMaxLength(120);
            e.Property(x => x.VerifiedByUserId).HasMaxLength(64);
            e.Property(x => x.RecommendedByUserId).HasMaxLength(64);
            e.Property(x => x.ApprovedByUserId).HasMaxLength(64);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.ApplicationCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.HasOne(x => x.Samity).WithMany(s => s.GroupLoanApplications).HasForeignKey(x => x.SamityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.LoanProduct).WithMany().HasForeignKey(x => x.LoanProductId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<GroupLoanMemberAllocation>(e =>
        {
            e.ToTable("GroupLoanMemberAllocations");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestedAmount).HasPrecision(18, 2);
            e.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            e.Property(x => x.ProcessingFee).HasPrecision(18, 2);
            e.Property(x => x.EstimatedMonthlyCapacity).HasPrecision(18, 2);
            e.Property(x => x.ExistingOutstanding).HasPrecision(18, 2);
            e.Property(x => x.SavingsBalance).HasPrecision(18, 2);
            e.Property(x => x.EligibilityNotes).HasMaxLength(400);
            e.Property(x => x.GuarantorNotes).HasMaxLength(300);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.GroupLoanApplicationId, x.MemberId }).IsUnique();
            e.HasOne(x => x.GroupLoanApplication).WithMany(a => a.Allocations).HasForeignKey(x => x.GroupLoanApplicationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.GuarantorMember).WithMany().HasForeignKey(x => x.GuarantorMemberId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<GroupLoanApprovalHistory>(e =>
        {
            e.ToTable("GroupLoanApprovalHistories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Stage).HasMaxLength(40).IsRequired();
            e.Property(x => x.ActorUserId).HasMaxLength(64);
            e.Property(x => x.ActorName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ActorRole).HasMaxLength(60).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.GroupLoanApplication).WithMany(a => a.ApprovalHistory).HasForeignKey(x => x.GroupLoanApplicationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SmsReminderLog>(e =>
        {
            e.ToTable("SmsReminderLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.LogCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.MemberName).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.SamityName).HasMaxLength(160);
            e.Property(x => x.Message).HasMaxLength(600);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        // Cash Handover (Operations & Control Phase 1)
        builder.Entity<CashHandover>(e =>
        {
            e.ToTable("CashHandovers");
            e.HasKey(x => x.Id);
            e.Property(x => x.HandoverNo).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.HandoverNo }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.HandoverDate, x.OfficerUserName })
                .IsUnique()
                .HasFilter("[Stage] <> 4 AND [IsDeleted] = 0");
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.HandoverDate, x.Stage });
            e.Property(x => x.OfficerUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.OfficerDisplayName).HasMaxLength(150).IsRequired();
            e.Property(x => x.CashCollectionsTotal).HasPrecision(18, 2);
            e.Property(x => x.CashSavingsDepositsTotal).HasPrecision(18, 2);
            e.Property(x => x.ExpectedCashAmount).HasPrecision(18, 2);
            e.Property(x => x.PhysicalCashAmount).HasPrecision(18, 2);
            e.Property(x => x.VarianceAmount).HasPrecision(18, 2);
            e.Property(x => x.SubmittedBy).HasMaxLength(100).IsRequired();
            e.Property(x => x.SubmissionRemarks).HasMaxLength(500);
            e.Property(x => x.CashierUserName).HasMaxLength(100);
            e.Property(x => x.CashierRemarks).HasMaxLength(500);
            e.Property(x => x.ManagerUserName).HasMaxLength(100);
            e.Property(x => x.ManagerRemarks).HasMaxLength(500);
            e.Property(x => x.RejectedBy).HasMaxLength(100);
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.Property(x => x.DiscrepancyResolutionNotes).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CashHandoverHistory>(e =>
        {
            e.ToTable("CashHandoverHistories");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.CashHandoverId, x.ActionAtUtc });
            e.Property(x => x.Action).HasMaxLength(60).IsRequired();
            e.Property(x => x.ActorUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ActorRole).HasMaxLength(60).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.CashHandover).WithMany(h => h.History).HasForeignKey(x => x.CashHandoverId).OnDelete(DeleteBehavior.Restrict);
        });

        // Branch Day-End Close (Operations & Control Phase 1)
        builder.Entity<BranchDayEndClose>(e =>
        {
            e.ToTable("BranchDayEndCloses");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.BusinessDate })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            e.Property(x => x.CashOpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.CashCollectionsTotal).HasPrecision(18, 2);
            e.Property(x => x.CashSavingsDepositsTotal).HasPrecision(18, 2);
            e.Property(x => x.CashDisbursementsTotal).HasPrecision(18, 2);
            e.Property(x => x.CashWithdrawalsTotal).HasPrecision(18, 2);
            e.Property(x => x.CashClosingBalance).HasPrecision(18, 2);
            e.Property(x => x.ChecklistJson).HasMaxLength(4000);
            e.Property(x => x.RequestedBy).HasMaxLength(100);
            e.Property(x => x.RequestRemarks).HasMaxLength(500);
            e.Property(x => x.ApprovedBy).HasMaxLength(100);
            e.Property(x => x.ApprovalRemarks).HasMaxLength(500);
            e.Property(x => x.ReopenedBy).HasMaxLength(100);
            e.Property(x => x.ReopenReason).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BranchDayEndHistory>(e =>
        {
            e.ToTable("BranchDayEndHistories");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.BranchDayEndCloseId, x.ActionAtUtc });
            e.Property(x => x.Action).HasMaxLength(60).IsRequired();
            e.Property(x => x.ActorUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ActorRole).HasMaxLength(60).IsRequired();
            e.Property(x => x.ReasonOrRemarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.BranchDayEndClose).WithMany(d => d.History).HasForeignKey(x => x.BranchDayEndCloseId).OnDelete(DeleteBehavior.Restrict);
        });

        // Loan Provisioning Config, Runs & Details (Operations & Control Phase 2)
        builder.Entity<LoanProvisionConfig>(e =>
        {
            e.ToTable("LoanProvisionConfigs", t =>
            {
                t.HasCheckConstraint("CK_LoanProvisionConfigs_DpdRange", "[MinDpd] >= 0 AND [MaxDpd] >= [MinDpd]");
                t.HasCheckConstraint("CK_LoanProvisionConfigs_Rate", "[ProvisionRatePercent] >= 0 AND [ProvisionRatePercent] <= 100");
                t.HasCheckConstraint("CK_LoanProvisionConfigs_WriteOffDpd", "[WriteOffEligibilityDpd] >= 1");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.ClassificationKey).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.ClassificationKey }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.Property(x => x.ProvisionRatePercent).HasPrecision(5, 2);
            e.Property(x => x.ProvisionExpenseGlAccountCode).HasMaxLength(20);
            e.Property(x => x.ProvisionReserveGlAccountCode).HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<LoanProvisionRun>(e =>
        {
            e.ToTable("LoanProvisionRuns");
            e.HasKey(x => x.Id);
            e.Property(x => x.RunCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.RunCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.RunDate, x.Status });
            e.Property(x => x.TotalOutstandingPrincipal).HasPrecision(18, 2);
            e.Property(x => x.TotalRequiredProvision).HasPrecision(18, 2);
            e.Property(x => x.TotalExistingReserve).HasPrecision(18, 2);
            e.Property(x => x.NetAdjustmentAmount).HasPrecision(18, 2);
            e.Property(x => x.VoucherNo).HasMaxLength(32);
            e.Property(x => x.PostedBy).HasMaxLength(100);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<LoanProvisionDetail>(e =>
        {
            e.ToTable("LoanProvisionDetails");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.LoanProvisionRunId, x.LoanId }).IsUnique();
            e.Property(x => x.ClassificationKey).HasMaxLength(40).IsRequired();
            e.Property(x => x.ProvisionRatePercent).HasPrecision(5, 2);
            e.Property(x => x.OutstandingPrincipal).HasPrecision(18, 2);
            e.Property(x => x.RequiredProvisionAmount).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.LoanProvisionRun).WithMany(r => r.Details).HasForeignKey(x => x.LoanProvisionRunId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });

        // Officer Performance Targets, History & Snapshots (Operations & Control Phase 2)
        builder.Entity<OfficerPerformanceTarget>(e =>
        {
            e.ToTable("OfficerPerformanceTargets", t =>
            {
                t.HasCheckConstraint("CK_OfficerTargets_NonNegative", "[CollectionTargetAmount] >= 0 AND [DisbursementTargetAmount] >= 0 AND [NewMemberTarget] >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.OfficerUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PeriodMonth).HasMaxLength(7).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.OfficerUserName, x.PeriodMonth }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.Property(x => x.CollectionTargetAmount).HasPrecision(18, 2);
            e.Property(x => x.DisbursementTargetAmount).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OfficerTargetHistory>(e =>
        {
            e.ToTable("OfficerTargetHistories");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.OfficerPerformanceTargetId, x.ChangedAtUtc });
            e.Property(x => x.OfficerUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PeriodMonth).HasMaxLength(7).IsRequired();
            e.Property(x => x.PreviousCollectionTarget).HasPrecision(18, 2);
            e.Property(x => x.NewCollectionTarget).HasPrecision(18, 2);
            e.Property(x => x.PreviousDisbursementTarget).HasPrecision(18, 2);
            e.Property(x => x.NewDisbursementTarget).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.ChangedBy).HasMaxLength(100).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Target).WithMany(t => t.History).HasForeignKey(x => x.OfficerPerformanceTargetId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OfficerPerformanceSnapshot>(e =>
        {
            e.ToTable("OfficerPerformanceSnapshots");
            e.HasKey(x => x.Id);
            e.Property(x => x.OfficerUserName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PeriodKey).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.BranchId, x.OfficerUserName, x.PeriodKey }).IsUnique().HasFilter("[IsDeleted] = 0");
            e.Property(x => x.TotalCollected).HasPrecision(18, 2);
            e.Property(x => x.PrincipalCollected).HasPrecision(18, 2);
            e.Property(x => x.InterestCollected).HasPrecision(18, 2);
            e.Property(x => x.PenaltyCollected).HasPrecision(18, 2);
            e.Property(x => x.TargetAmount).HasPrecision(18, 2);
            e.Property(x => x.AchievementPercent).HasPrecision(8, 2);
            e.Property(x => x.CashVerifiedPercent).HasPrecision(5, 2);
            e.Property(x => x.ApplicationsAmount).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        // Backup, Restore & Data Integrity Check Logs (Operations & Control Phase 2)
        builder.Entity<SystemBackupLog>(e =>
        {
            e.ToTable("SystemBackupLogs", t =>
            {
                t.HasCheckConstraint("CK_SystemBackupLogs_Size", "[FileSizeBytes] >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.BackupCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.BackupCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExecutedAtUtc });
            e.Property(x => x.DatabaseName).HasMaxLength(128).IsRequired();
            e.Property(x => x.BackupType).HasMaxLength(32).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
            e.Property(x => x.Sha256Checksum).HasMaxLength(128).IsRequired();
            e.Property(x => x.VerifiedBy).HasMaxLength(100);
            e.Property(x => x.ExecutedBy).HasMaxLength(100).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<SystemRestoreLog>(e =>
        {
            e.ToTable("SystemRestoreLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.RestoreCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.RestoreCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExecutedAtUtc });
            e.Property(x => x.SourceBackupPath).HasMaxLength(500).IsRequired();
            e.Property(x => x.TargetDatabaseName).HasMaxLength(128).IsRequired();
            e.Property(x => x.ExpectedChecksum).HasMaxLength(128).IsRequired();
            e.Property(x => x.ExecutedBy).HasMaxLength(100).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.SystemBackupLog).WithMany().HasForeignKey(x => x.SystemBackupLogId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DataIntegrityCheckLog>(e =>
        {
            e.ToTable("DataIntegrityCheckLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.CheckCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.CheckCode }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExecutedAtUtc });
            e.Property(x => x.IssuesJson).HasMaxLength(4000);
            e.Property(x => x.ExecutedBy).HasMaxLength(100).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        // ApplicationUser Multi-Tenant Index
        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.FullNameBn).HasMaxLength(150);
            e.HasIndex(x => new { x.TenantId, x.UserName });
        });

        // Global Multi-Tenant + Soft-Delete Query Filters for all ITenantEntity
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                var param = Expression.Parameter(entityType.ClrType, "e");
                var tenantProp = Expression.Property(param, nameof(ITenantEntity.TenantId));
                var currentTenant = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
                var hasTenant = Expression.Property(Expression.Constant(this), nameof(HasCurrentTenant));

                var tenantMatch = Expression.OrElse(
                    Expression.Not(hasTenant),
                    Expression.Equal(tenantProp, currentTenant)
                );

                Expression filter = tenantMatch;
                if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
                {
                    var isDeletedProp = Expression.Property(param, nameof(BaseEntity.IsDeleted));
                    var notDeleted = Expression.Equal(isDeletedProp, Expression.Constant(false));
                    filter = Expression.AndAlso(tenantMatch, notDeleted);
                }

                var lambda = Expression.Lambda(filter, param);
                builder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }
    }

    private Guid CurrentTenantId => _tenantContext.TenantId;
    private bool HasCurrentTenant => _tenantContext.HasTenant;

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var actor = _tenantContext.UserName ?? "system";

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.CreatedBy ??= actor;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.UpdatedBy = actor;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty && _tenantContext.HasTenant)
            {
                entry.Entity.TenantId = _tenantContext.TenantId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
