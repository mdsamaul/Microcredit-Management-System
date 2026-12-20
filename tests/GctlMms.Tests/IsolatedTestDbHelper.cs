using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Tests;

internal static class IsolatedTestDbHelper
{
    public sealed class TestTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "test-user";
        public string? UserName { get; set; } = "test-user";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    public static async Task<string> CreateSeededLocalDbAsync(bool applyMigrations = true)
    {
        var dbName = $"GctlMmsDb_Iso_{Guid.NewGuid():N}";
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var adminCtx = new TestTenantContext { UserRole = AppRoles.Admin };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;

        await using var db = new AppDbContext(opts, adminCtx);
        if (applyMigrations)
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();

        if (!await db.Tenants.AnyAsync())
        {
            db.Tenants.Add(new Tenant
            {
                Id = DbSeeder.DefaultTenantId,
                Code = "GCTL",
                NameEn = "GCTL Microcredit",
                NameBn = "জিসিটিএল",
                ShortName = "GCTL",
                IsActive = true
            });
        }

        if (!await db.Roles.AnyAsync())
        {
            foreach (var roleName in AppRoles.All)
            {
                db.Roles.Add(new GctlMms.Infrastructure.Identity.ApplicationRole
                {
                    Name = roleName,
                    NormalizedName = roleName.ToUpperInvariant(),
                    ConcurrencyStamp = Guid.NewGuid().ToString("N")
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Branches.AnyAsync())
        {
            var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Main Branch", NameBn = "ঢাকা", IsActive = true };
            var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
            db.Branches.AddRange(b1, b2);
            await db.SaveChangesAsync();

            var m1 = new Member
            {
                TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberCode = "MEM-DH-1001",
                FullName = "Fatema Begum", FatherOrSpouseName = "Rahim", DateOfBirth = new DateOnly(1990, 1, 1),
                Occupation = "Tailoring", MonthlyIncome = 20000m, Phone = "01711000001",
                PresentAddress = "Dhaka", PermanentAddress = "Dhaka", NidNumber = "1990000000001",
                NidVerified = true, VerificationStatus = KycVerificationStatus.Verified, Status = MemberStatus.Active
            };
            var m2 = new Member
            {
                TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberCode = "MEM-DH-1002",
                FullName = "Karima Khatun", FatherOrSpouseName = "Karim", DateOfBirth = new DateOnly(1991, 2, 2),
                Occupation = "Grocery", MonthlyIncome = 25000m, Phone = "01711000002",
                PresentAddress = "Dhaka", PermanentAddress = "Dhaka", NidNumber = "1991000000002",
                NidVerified = true, VerificationStatus = KycVerificationStatus.Verified, Status = MemberStatus.Active
            };
            var m3 = new Member
            {
                TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, MemberCode = "MEM-CT-2001",
                FullName = "Salma Akter", FatherOrSpouseName = "Salam", DateOfBirth = new DateOnly(1992, 3, 3),
                Occupation = "Farming", MonthlyIncome = 18000m, Phone = "01711000003",
                PresentAddress = "Chattogram", PermanentAddress = "Chattogram", NidNumber = "1992000000003",
                NidVerified = true, VerificationStatus = KycVerificationStatus.Verified, Status = MemberStatus.Active
            };
            db.Members.AddRange(m1, m2, m3);
            await db.SaveChangesAsync();

            var smt1 = new Samity
            {
                TenantId = DbSeeder.DefaultTenantId, SamityCode = "SMT-001", Name = "Dhaka Samity 1",
                CenterName = "Dhaka Center", BranchId = b1.Id, LeaderMemberId = m1.Id,
                MeetingDay = "Sunday", MeetingTime = "10:00", Status = "Active",
                VerificationStatus = GroupVerificationStatus.Verified,
                Members = new List<SamityMember>
                {
                    new() { TenantId = DbSeeder.DefaultTenantId, MemberId = m1.Id, IsActive = true },
                    new() { TenantId = DbSeeder.DefaultTenantId, MemberId = m2.Id, IsActive = true }
                }
            };
            db.Samities.Add(smt1);

            db.ChartOfAccounts.AddRange(
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio", NameBn = "ঋণ পোর্টফোলিও", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = "Processing Fee Income", NameBn = "প্রসেসিং ফি আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
                new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4030", NameEn = "Penalty Income", NameBn = "জরিমানা আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true }
            );

            var lp1 = new LoanProduct
            {
                TenantId = DbSeeder.DefaultTenantId, Code = "LP-GEN", NameEn = "General Microcredit", NameBn = "সাধারণ ক্ষুদ্রঋণ",
                MinAmount = 5000m, MaxAmount = 50000m, DefaultInterestRate = 20m, DefaultInterestMethod = InterestMethod.Declining,
                DefaultRepaymentMethod = RepaymentMethod.Emi, DefaultFrequency = InstallmentFrequency.Monthly,
                DefaultInstallments = 12, ProcessingFeePercent = 1m, InsurancePercent = 0.5m, IsActive = true
            };
            var lp2 = new LoanProduct
            {
                TenantId = DbSeeder.DefaultTenantId, Code = "LP-SME", NameEn = "SME Business Loan", NameBn = "এসএমই ঋণ",
                MinAmount = 20000m, MaxAmount = 500000m, DefaultInterestRate = 18m, DefaultInterestMethod = InterestMethod.Declining,
                DefaultRepaymentMethod = RepaymentMethod.Emi, DefaultFrequency = InstallmentFrequency.Monthly,
                DefaultInstallments = 24, ProcessingFeePercent = 1m, InsurancePercent = 0.5m, IsActive = true
            };
            db.LoanProducts.AddRange(lp1, lp2);
            await db.SaveChangesAsync();
        }

        return connStr;
    }

    public static async Task EnsureDashboardStoredProceduresAsync(string connStr)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
        await using var db = new AppDbContext(opts, new TestTenantContext());

        var procs = new[]
        {
            """
            CREATE OR ALTER PROCEDURE dbo.sp_Dashboard_GetBranchPerformance
                @TenantId UNIQUEIDENTIFIER,
                @BranchId UNIQUEIDENTIFIER = NULL,
                @FromDate DATE = NULL,
                @ToDate DATE = NULL,
                @LoanProductId UNIQUEIDENTIFIER = NULL,
                @LoanStatus INT = NULL
            AS
            BEGIN
                SET NOCOUNT ON;
                SELECT
                    b.NameEn AS BranchName,
                    ISNULL((SELECT SUM(l.ApprovedAmount) FROM dbo.Loans l WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND l.BranchId = b.Id AND l.Status IN (5, 6) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND (@FromDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) >= @FromDate) AND (@ToDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) <= @ToDate)), 0) AS Disbursed,
                    ISNULL((SELECT SUM(c.TotalPaid) FROM dbo.LoanCollections c INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0 WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.BranchId = b.Id AND c.Status = 0 AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND (@FromDate IS NULL OR c.CollectionDate >= @FromDate) AND (@ToDate IS NULL OR c.CollectionDate <= @ToDate)), 0) AS Collections,
                    ISNULL((SELECT SUM(sa.Balance) FROM dbo.SavingsAccounts sa WHERE sa.IsDeleted = 0 AND sa.TenantId = @TenantId AND sa.BranchId = b.Id), 0) AS Savings
                FROM dbo.Branches b
                WHERE b.IsDeleted = 0 AND b.TenantId = @TenantId AND (@BranchId IS NULL OR b.Id = @BranchId)
                ORDER BY b.BranchCode;
            END
            """,
            """
            CREATE OR ALTER PROCEDURE dbo.sp_Dashboard_GetChartTrends
                @TenantId UNIQUEIDENTIFIER,
                @BranchId UNIQUEIDENTIFIER = NULL,
                @LoanProductId UNIQUEIDENTIFIER = NULL,
                @LoanStatus INT = NULL,
                @EndDate DATE = NULL
            AS
            BEGIN
                SET NOCOUNT ON;
                IF @EndDate IS NULL SET @EndDate = CAST(GETDATE() AS DATE);
                DECLARE @BaseMonth DATE = DATEFROMPARTS(YEAR(@EndDate), MONTH(@EndDate), 1);
                ;WITH Months AS (
                    SELECT 5 AS Offset, DATEADD(MONTH, -5, @BaseMonth) AS MStart
                    UNION ALL SELECT 4, DATEADD(MONTH, -4, @BaseMonth)
                    UNION ALL SELECT 3, DATEADD(MONTH, -3, @BaseMonth)
                    UNION ALL SELECT 2, DATEADD(MONTH, -2, @BaseMonth)
                    UNION ALL SELECT 1, DATEADD(MONTH, -1, @BaseMonth)
                    UNION ALL SELECT 0, @BaseMonth
                )
                SELECT
                    FORMAT(m.MStart, 'MMM') AS MonthLabel,
                    ISNULL((SELECT SUM(c.TotalPaid) FROM dbo.LoanCollections c INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0 WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.Status = 0 AND (@BranchId IS NULL OR c.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND c.CollectionDate >= m.MStart AND c.CollectionDate <= EOMONTH(m.MStart)), 0) AS Collected,
                    ISNULL((SELECT SUM(l.ApprovedAmount) FROM dbo.Loans l WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND l.DisbursedDate IS NOT NULL AND (@BranchId IS NULL OR l.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND l.DisbursedDate >= m.MStart AND l.DisbursedDate <= EOMONTH(m.MStart)), 0) AS Disbursed,
                    ISNULL((SELECT SUM(st.Amount) FROM dbo.SavingsTransactions st WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId AND st.Type = 0 AND (@BranchId IS NULL OR st.BranchId = @BranchId) AND st.TransactionDate >= m.MStart AND st.TransactionDate <= EOMONTH(m.MStart)), 0) AS SavingsDeposits,
                    ISNULL((SELECT SUM(st.Amount) FROM dbo.SavingsTransactions st WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId AND st.Type = 1 AND (@BranchId IS NULL OR st.BranchId = @BranchId) AND st.TransactionDate >= m.MStart AND st.TransactionDate <= EOMONTH(m.MStart)), 0) AS SavingsWithdrawals
                FROM Months m
                ORDER BY m.MStart;
            END
            """,
            """
            CREATE OR ALTER PROCEDURE dbo.sp_Dashboard_GetRecentActivities
                @TenantId UNIQUEIDENTIFIER,
                @BranchId UNIQUEIDENTIFIER = NULL,
                @FromDate DATE = NULL,
                @ToDate DATE = NULL,
                @LoanProductId UNIQUEIDENTIFIER = NULL,
                @LoanStatus INT = NULL,
                @TopN INT = 8
            AS
            BEGIN
                SET NOCOUNT ON;
                SELECT TOP (@TopN) TxDate, RefNo, TxType, MemberName, BranchCode, Amount, IsInflow
                FROM (
                    SELECT c.CollectionDate AS TxDate, c.ReceiptNo AS RefNo, CAST('Loan Collection' AS NVARCHAR(64)) AS TxType, ISNULL(m.FullName, '-') AS MemberName, ISNULL(b.BranchCode, '-') AS BranchCode, c.TotalPaid AS Amount, CAST(1 AS BIT) AS IsInflow
                    FROM dbo.LoanCollections c INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0 LEFT JOIN dbo.Members m ON m.Id = c.MemberId LEFT JOIN dbo.Branches b ON b.Id = c.BranchId
                    WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.Status = 0 AND (@BranchId IS NULL OR c.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND (@FromDate IS NULL OR c.CollectionDate >= @FromDate) AND (@ToDate IS NULL OR c.CollectionDate <= @ToDate)
                    UNION ALL
                    SELECT st.TransactionDate AS TxDate, st.RefNo AS RefNo, CASE st.Type WHEN 0 THEN N'Savings Deposit' WHEN 1 THEN N'Savings Withdrawal' ELSE N'Savings InterestCredit' END AS TxType, ISNULL(m.FullName, '-') AS MemberName, ISNULL(b.BranchCode, '-') AS BranchCode, st.Amount AS Amount, CAST(CASE WHEN st.Type IN (0, 2) THEN 1 ELSE 0 END AS BIT) AS IsInflow
                    FROM dbo.SavingsTransactions st LEFT JOIN dbo.Members m ON m.Id = st.MemberId LEFT JOIN dbo.Branches b ON b.Id = st.BranchId
                    WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId AND (@BranchId IS NULL OR st.BranchId = @BranchId) AND (@LoanProductId IS NULL) AND (@LoanStatus IS NULL) AND (@FromDate IS NULL OR st.TransactionDate >= @FromDate) AND (@ToDate IS NULL OR st.TransactionDate <= @ToDate)
                    UNION ALL
                    SELECT l.DisbursedDate AS TxDate, l.LoanCode AS RefNo, CAST('Loan Disbursement' AS NVARCHAR(64)) AS TxType, ISNULL(m.FullName, '-') AS MemberName, ISNULL(b.BranchCode, '-') AS BranchCode, l.NetDisbursedAmount AS Amount, CAST(0 AS BIT) AS IsInflow
                    FROM dbo.Loans l LEFT JOIN dbo.Members m ON m.Id = l.MemberId LEFT JOIN dbo.Branches b ON b.Id = l.BranchId
                    WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND l.DisbursedDate IS NOT NULL AND (@BranchId IS NULL OR l.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus) AND (@FromDate IS NULL OR l.DisbursedDate >= @FromDate) AND (@ToDate IS NULL OR l.DisbursedDate <= @ToDate)
                ) t
                ORDER BY TxDate DESC, RefNo DESC;
            END
            """,
            """
            CREATE OR ALTER PROCEDURE dbo.sp_Dashboard_GetSummary
                @TenantId UNIQUEIDENTIFIER,
                @BranchId UNIQUEIDENTIFIER = NULL,
                @FromDate DATE = NULL,
                @ToDate DATE = NULL,
                @LoanProductId UNIQUEIDENTIFIER = NULL,
                @LoanStatus INT = NULL,
                @Today DATE = NULL
            AS
            BEGIN
                SET NOCOUNT ON;
                IF @Today IS NULL SET @Today = CAST(GETDATE() AS DATE);
                DECLARE @MonthStart DATE = DATEFROMPARTS(YEAR(@Today), MONTH(@Today), 1);
                DECLARE @MonthEnd DATE = EOMONTH(@Today);
                DECLARE @TotalMembers INT = 0, @ActiveMembers INT = 0, @InactiveMembers INT = 0, @PendingKyc INT = 0;
                SELECT @TotalMembers = COUNT(*), @ActiveMembers = ISNULL(SUM(CASE WHEN Status = 1 THEN 1 ELSE 0 END), 0), @InactiveMembers = ISNULL(SUM(CASE WHEN Status <> 1 THEN 1 ELSE 0 END), 0), @PendingKyc = ISNULL(SUM(CASE WHEN VerificationStatus = 0 THEN 1 ELSE 0 END), 0)
                FROM dbo.Members WHERE IsDeleted = 0 AND TenantId = @TenantId AND (@BranchId IS NULL OR BranchId = @BranchId);
                DECLARE @TotalGroups INT = 0;
                SELECT @TotalGroups = COUNT(*) FROM dbo.Samities WHERE IsDeleted = 0 AND TenantId = @TenantId AND Status = 'Active' AND (@BranchId IS NULL OR BranchId = @BranchId);
                DECLARE @ActiveLoansCount INT = 0, @PendingLoanApplications INT = 0, @ApprovedLoansCount INT = 0, @TotalDisbursed DECIMAL(18,2) = 0, @TotalOutstanding DECIMAL(18,2) = 0, @TotalOverdue DECIMAL(18,2) = 0, @OverdueInstallmentsCount INT = 0, @Par1Amt DECIMAL(18,2) = 0, @Par30Amt DECIMAL(18,2) = 0;
                ;WITH SchedAgg AS (
                    SELECT s.LoanId, CAST(SUM(CASE WHEN s.PrincipalDue > s.PrincipalPaid THEN s.PrincipalDue - s.PrincipalPaid ELSE 0 END) AS DECIMAL(18,2)) AS PrincipalOut, CAST(SUM(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN s.TotalDue - s.TotalPaid ELSE 0 END) AS DECIMAL(18,2)) AS OverdueAmt, SUM(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN 1 ELSE 0 END) AS OverdueCnt, MAX(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN DATEDIFF(DAY, s.DueDate, @Today) ELSE 0 END) AS MaxDpd
                    FROM dbo.LoanScheduleItems s WHERE s.IsDeleted = 0 AND s.TenantId = @TenantId GROUP BY s.LoanId
                )
                SELECT @ActiveLoansCount = ISNULL(SUM(CASE WHEN l.Status = 5 THEN 1 ELSE 0 END), 0), @PendingLoanApplications = ISNULL(SUM(CASE WHEN l.Status IN (0, 1, 3) THEN 1 ELSE 0 END), 0), @ApprovedLoansCount = ISNULL(SUM(CASE WHEN l.Status = 2 THEN 1 ELSE 0 END), 0), @TotalDisbursed = ISNULL(SUM(CASE WHEN l.Status IN (5, 6) AND (@FromDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) >= @FromDate) AND (@ToDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) <= @ToDate) THEN l.ApprovedAmount ELSE 0 END), 0), @TotalOutstanding = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0), @TotalOverdue = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.OverdueAmt, 0) ELSE 0 END), 0), @OverdueInstallmentsCount = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.OverdueCnt, 0) ELSE 0 END), 0), @Par1Amt = ISNULL(SUM(CASE WHEN l.Status = 5 AND ISNULL(sa.MaxDpd, 0) >= 1 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0), @Par30Amt = ISNULL(SUM(CASE WHEN l.Status = 5 AND ISNULL(sa.MaxDpd, 0) > 30 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0)
                FROM dbo.Loans l LEFT JOIN SchedAgg sa ON sa.LoanId = l.Id WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND (@BranchId IS NULL OR l.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus);
                DECLARE @TodayCollection DECIMAL(18,2) = 0, @TodayColCount INT = 0, @MonthlyCollection DECIMAL(18,2) = 0;
                SELECT @TodayCollection = ISNULL(SUM(CASE WHEN c.CollectionDate = @Today THEN c.TotalPaid ELSE 0 END), 0), @TodayColCount = ISNULL(SUM(CASE WHEN c.CollectionDate = @Today THEN 1 ELSE 0 END), 0), @MonthlyCollection = ISNULL(SUM(CASE WHEN c.CollectionDate BETWEEN @MonthStart AND @MonthEnd THEN c.TotalPaid ELSE 0 END), 0)
                FROM dbo.LoanCollections c INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0 WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.Status = 0 AND (@BranchId IS NULL OR c.BranchId = @BranchId) AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId) AND (@LoanStatus IS NULL OR l.Status = @LoanStatus);
                DECLARE @TotalSavings DECIMAL(18,2) = 0, @TodaySavings DECIMAL(18,2) = 0, @TotalSavingsDeposits DECIMAL(18,2) = 0, @TotalSavingsWithdrawals DECIMAL(18,2) = 0, @PendingWithdrawals INT = 0;
                SELECT @TotalSavings = ISNULL(SUM(Balance), 0) FROM dbo.SavingsAccounts WHERE IsDeleted = 0 AND TenantId = @TenantId AND (@BranchId IS NULL OR BranchId = @BranchId);
                SELECT @TodaySavings = ISNULL(SUM(CASE WHEN TransactionDate = @Today AND Type = 0 THEN Amount ELSE 0 END), 0), @TotalSavingsDeposits = ISNULL(SUM(CASE WHEN Type = 0 AND (@FromDate IS NULL OR TransactionDate >= @FromDate) AND (@ToDate IS NULL OR TransactionDate <= @ToDate) THEN Amount ELSE 0 END), 0), @TotalSavingsWithdrawals = ISNULL(SUM(CASE WHEN Type = 1 AND (@FromDate IS NULL OR TransactionDate >= @FromDate) AND (@ToDate IS NULL OR TransactionDate <= @ToDate) THEN Amount ELSE 0 END), 0)
                FROM dbo.SavingsTransactions WHERE IsDeleted = 0 AND TenantId = @TenantId AND (@BranchId IS NULL OR BranchId = @BranchId);
                SELECT @PendingWithdrawals = COUNT(*) FROM dbo.SavingsWithdrawalRequests WHERE IsDeleted = 0 AND TenantId = @TenantId AND Status = 0 AND (@BranchId IS NULL OR BranchId = @BranchId);
                DECLARE @CashBalance DECIMAL(18,2) = 0, @BankBalance DECIMAL(18,2) = 0, @NetSurplus DECIMAL(18,2) = 0, @RawTrialDiff DECIMAL(18,2) = 0;
                SELECT @CashBalance = ISNULL(SUM(CASE WHEN coa.AccountCode = '1010' THEN vl.Debit - vl.Credit ELSE 0 END), 0), @BankBalance = ISNULL(SUM(CASE WHEN coa.AccountCode = '1020' THEN vl.Debit - vl.Credit ELSE 0 END), 0), @NetSurplus = ISNULL(SUM(CASE WHEN coa.Category = 4 THEN vl.Credit - vl.Debit WHEN coa.Category = 5 THEN -(vl.Debit - vl.Credit) ELSE 0 END), 0), @RawTrialDiff = ISNULL(SUM(vl.Debit - vl.Credit), 0)
                FROM dbo.VoucherLines vl INNER JOIN dbo.Vouchers v ON v.Id = vl.VoucherId AND v.IsDeleted = 0 INNER JOIN dbo.ChartOfAccounts coa ON coa.Id = vl.AccountId AND coa.IsDeleted = 0
                WHERE vl.IsDeleted = 0 AND vl.TenantId = @TenantId AND v.Status IN (0, 1) AND (@BranchId IS NULL OR v.BranchId = @BranchId) AND (@FromDate IS NULL OR v.PostingDate >= @FromDate) AND (@ToDate IS NULL OR v.PostingDate <= @ToDate);
                SELECT ISNULL(@TotalMembers, 0) AS TotalMembers, ISNULL(@ActiveMembers, 0) AS ActiveMembers, ISNULL(@InactiveMembers, 0) AS InactiveMembers, ISNULL(@TotalGroups, 0) AS TotalGroups, ISNULL(@ActiveLoansCount, 0) AS ActiveLoansCount, ISNULL(@PendingLoanApplications, 0) AS PendingLoanApplications, ISNULL(@ApprovedLoansCount, 0) AS ApprovedLoansCount, CAST(@TotalDisbursed AS DECIMAL(18,2)) AS TotalDisbursed, CAST(@TotalOutstanding AS DECIMAL(18,2)) AS TotalOutstanding, CAST(@TodayCollection AS DECIMAL(18,2)) AS TodayCollection, ISNULL(@TodayColCount, 0) AS TodayColCount, CAST(@MonthlyCollection AS DECIMAL(18,2)) AS MonthlyCollection, CAST(@TodaySavings AS DECIMAL(18,2)) AS TodaySavings, CAST(@TotalSavings AS DECIMAL(18,2)) AS TotalSavings, CAST(@TotalSavingsDeposits AS DECIMAL(18,2)) AS TotalSavingsDeposits, CAST(@TotalSavingsWithdrawals AS DECIMAL(18,2)) AS TotalSavingsWithdrawals, ISNULL(@OverdueInstallmentsCount, 0) AS OverdueInstallmentsCount, CAST(@TotalOverdue AS DECIMAL(18,2)) AS TotalOverdue, CAST(@Par1Amt AS DECIMAL(18,2)) AS Par1Amt, CAST(@Par30Amt AS DECIMAL(18,2)) AS Par30Amt, ISNULL(@PendingWithdrawals, 0) AS PendingWithdrawals, ISNULL(@PendingKyc, 0) AS PendingKyc, CAST(@CashBalance AS DECIMAL(18,2)) AS CashBalance, CAST(@BankBalance AS DECIMAL(18,2)) AS BankBalance, CAST(@NetSurplus AS DECIMAL(18,2)) AS NetSurplus, CAST(CASE WHEN ABS(@RawTrialDiff) < 0.01 THEN 1 ELSE 0 END AS BIT) AS IsTrialBalanced;
            END
            """
        };

        foreach (var sql in procs)
            await db.Database.ExecuteSqlRawAsync(sql);
    }

    public static async Task DropLocalDbAsync(string connStr)
    {
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
            await using var db = new AppDbContext(opts, new TestTenantContext());
            await db.Database.EnsureDeletedAsync();
        }
        catch { /* ignore cleanup failure */ }
    }
}
