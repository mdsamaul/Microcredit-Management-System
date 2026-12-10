-- ============================================================================
-- GCTL MMS — Phase 1: Dashboard Stored Procedures
-- Target Database: GctlMmsDb (NEVER touch GCTL_ERP_DB_Swift_2026)
-- All procedures are parameterized, tenant/branch isolated, NULL-safe,
-- and free of duplicate aggregation.
-- ============================================================================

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

    -- Members
    DECLARE @TotalMembers INT = 0, @ActiveMembers INT = 0, @InactiveMembers INT = 0, @PendingKyc INT = 0;
    SELECT
        @TotalMembers = COUNT(*),
        @ActiveMembers = SUM(CASE WHEN Status = 1 THEN 1 ELSE 0 END),
        @InactiveMembers = SUM(CASE WHEN Status <> 1 THEN 1 ELSE 0 END),
        @PendingKyc = SUM(CASE WHEN VerificationStatus = 0 THEN 1 ELSE 0 END)
    FROM dbo.Members
    WHERE IsDeleted = 0
      AND TenantId = @TenantId
      AND (@BranchId IS NULL OR BranchId = @BranchId);

    -- Groups (Samities)
    DECLARE @TotalGroups INT = 0;
    SELECT @TotalGroups = COUNT(*)
    FROM dbo.Samities
    WHERE IsDeleted = 0
      AND TenantId = @TenantId
      AND Status = 'Active'
      AND (@BranchId IS NULL OR BranchId = @BranchId);

    -- Loans & Schedule Risk (aggregated per loan first to prevent duplicate counting)
    DECLARE @ActiveLoansCount INT = 0,
            @PendingLoanApplications INT = 0,
            @ApprovedLoansCount INT = 0,
            @TotalDisbursed DECIMAL(18,2) = 0,
            @TotalOutstanding DECIMAL(18,2) = 0,
            @TotalOverdue DECIMAL(18,2) = 0,
            @OverdueInstallmentsCount INT = 0,
            @Par1Amt DECIMAL(18,2) = 0,
            @Par30Amt DECIMAL(18,2) = 0;

    ;WITH SchedAgg AS (
        SELECT
            s.LoanId,
            CAST(SUM(CASE WHEN s.PrincipalDue > s.PrincipalPaid THEN s.PrincipalDue - s.PrincipalPaid ELSE 0 END) AS DECIMAL(18,2)) AS PrincipalOut,
            CAST(SUM(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN s.TotalDue - s.TotalPaid ELSE 0 END) AS DECIMAL(18,2)) AS OverdueAmt,
            SUM(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN 1 ELSE 0 END) AS OverdueCnt,
            MAX(CASE WHEN s.Status NOT IN (2, 4) AND s.DueDate < @Today AND s.TotalDue > s.TotalPaid THEN DATEDIFF(DAY, s.DueDate, @Today) ELSE 0 END) AS MaxDpd
        FROM dbo.LoanScheduleItems s
        WHERE s.IsDeleted = 0 AND s.TenantId = @TenantId
        GROUP BY s.LoanId
    )
    SELECT
        @ActiveLoansCount = ISNULL(SUM(CASE WHEN l.Status = 5 THEN 1 ELSE 0 END), 0),
        @PendingLoanApplications = ISNULL(SUM(CASE WHEN l.Status IN (0, 1, 3) THEN 1 ELSE 0 END), 0),
        @ApprovedLoansCount = ISNULL(SUM(CASE WHEN l.Status = 2 THEN 1 ELSE 0 END), 0),
        @TotalDisbursed = ISNULL(SUM(CASE WHEN l.Status IN (5, 6)
            AND (@FromDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) >= @FromDate)
            AND (@ToDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) <= @ToDate)
            THEN l.ApprovedAmount ELSE 0 END), 0),
        @TotalOutstanding = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0),
        @TotalOverdue = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.OverdueAmt, 0) ELSE 0 END), 0),
        @OverdueInstallmentsCount = ISNULL(SUM(CASE WHEN l.Status = 5 THEN ISNULL(sa.OverdueCnt, 0) ELSE 0 END), 0),
        @Par1Amt = ISNULL(SUM(CASE WHEN l.Status = 5 AND ISNULL(sa.MaxDpd, 0) >= 1 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0),
        @Par30Amt = ISNULL(SUM(CASE WHEN l.Status = 5 AND ISNULL(sa.MaxDpd, 0) > 30 THEN ISNULL(sa.PrincipalOut, 0) ELSE 0 END), 0)
    FROM dbo.Loans l
    LEFT JOIN SchedAgg sa ON sa.LoanId = l.Id
    WHERE l.IsDeleted = 0
      AND l.TenantId = @TenantId
      AND (@BranchId IS NULL OR l.BranchId = @BranchId)
      AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
      AND (@LoanStatus IS NULL OR l.Status = @LoanStatus);

    -- Collections
    DECLARE @TodayCollection DECIMAL(18,2) = 0,
            @TodayColCount INT = 0,
            @MonthlyCollection DECIMAL(18,2) = 0;

    SELECT
        @TodayCollection = ISNULL(SUM(CASE WHEN c.CollectionDate = @Today THEN c.TotalPaid ELSE 0 END), 0),
        @TodayColCount = ISNULL(SUM(CASE WHEN c.CollectionDate = @Today THEN 1 ELSE 0 END), 0),
        @MonthlyCollection = ISNULL(SUM(CASE WHEN c.CollectionDate BETWEEN @MonthStart AND @MonthEnd THEN c.TotalPaid ELSE 0 END), 0)
    FROM dbo.LoanCollections c
    INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0
    WHERE c.IsDeleted = 0
      AND c.TenantId = @TenantId
      AND c.Status = 0 -- Posted
      AND (@BranchId IS NULL OR c.BranchId = @BranchId)
      AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
      AND (@LoanStatus IS NULL OR l.Status = @LoanStatus);

    -- Savings
    DECLARE @TotalSavings DECIMAL(18,2) = 0,
            @TodaySavings DECIMAL(18,2) = 0,
            @TotalSavingsDeposits DECIMAL(18,2) = 0,
            @TotalSavingsWithdrawals DECIMAL(18,2) = 0,
            @PendingWithdrawals INT = 0;

    SELECT @TotalSavings = ISNULL(SUM(Balance), 0)
    FROM dbo.SavingsAccounts
    WHERE IsDeleted = 0
      AND TenantId = @TenantId
      AND (@BranchId IS NULL OR BranchId = @BranchId);

    SELECT
        @TodaySavings = ISNULL(SUM(CASE WHEN TransactionDate = @Today AND Type = 0 THEN Amount ELSE 0 END), 0),
        @TotalSavingsDeposits = ISNULL(SUM(CASE WHEN Type = 0
            AND (@FromDate IS NULL OR TransactionDate >= @FromDate)
            AND (@ToDate IS NULL OR TransactionDate <= @ToDate)
            THEN Amount ELSE 0 END), 0),
        @TotalSavingsWithdrawals = ISNULL(SUM(CASE WHEN Type = 1
            AND (@FromDate IS NULL OR TransactionDate >= @FromDate)
            AND (@ToDate IS NULL OR TransactionDate <= @ToDate)
            THEN Amount ELSE 0 END), 0)
    FROM dbo.SavingsTransactions
    WHERE IsDeleted = 0
      AND TenantId = @TenantId
      AND (@BranchId IS NULL OR BranchId = @BranchId);

    SELECT @PendingWithdrawals = COUNT(*)
    FROM dbo.SavingsWithdrawalRequests
    WHERE IsDeleted = 0
      AND TenantId = @TenantId
      AND Status = 0 -- Pending
      AND (@BranchId IS NULL OR BranchId = @BranchId);

    -- Accounting (Posted + Reversed so reversals cancel out cleanly)
    DECLARE @CashBalance DECIMAL(18,2) = 0,
            @BankBalance DECIMAL(18,2) = 0,
            @NetSurplus DECIMAL(18,2) = 0,
            @RawTrialDiff DECIMAL(18,2) = 0;

    SELECT
        @CashBalance = ISNULL(SUM(CASE WHEN coa.AccountCode = '1010' THEN vl.Debit - vl.Credit ELSE 0 END), 0),
        @BankBalance = ISNULL(SUM(CASE WHEN coa.AccountCode = '1020' THEN vl.Debit - vl.Credit ELSE 0 END), 0),
        @NetSurplus = ISNULL(SUM(CASE WHEN coa.Category = 4 THEN vl.Credit - vl.Debit
                                      WHEN coa.Category = 5 THEN -(vl.Debit - vl.Credit)
                                      ELSE 0 END), 0),
        @RawTrialDiff = ISNULL(SUM(vl.Debit - vl.Credit), 0)
    FROM dbo.VoucherLines vl
    INNER JOIN dbo.Vouchers v ON v.Id = vl.VoucherId AND v.IsDeleted = 0
    INNER JOIN dbo.ChartOfAccounts coa ON coa.Id = vl.AccountId AND coa.IsDeleted = 0
    WHERE vl.IsDeleted = 0
      AND vl.TenantId = @TenantId
      AND v.Status IN (0, 1) -- Posted + Reversed
      AND (@BranchId IS NULL OR v.BranchId = @BranchId)
      AND (@FromDate IS NULL OR v.PostingDate >= @FromDate)
      AND (@ToDate IS NULL OR v.PostingDate <= @ToDate);

    SELECT
        ISNULL(@TotalMembers, 0) AS TotalMembers,
        ISNULL(@ActiveMembers, 0) AS ActiveMembers,
        ISNULL(@InactiveMembers, 0) AS InactiveMembers,
        ISNULL(@TotalGroups, 0) AS TotalGroups,
        ISNULL(@ActiveLoansCount, 0) AS ActiveLoansCount,
        ISNULL(@PendingLoanApplications, 0) AS PendingLoanApplications,
        ISNULL(@ApprovedLoansCount, 0) AS ApprovedLoansCount,
        CAST(@TotalDisbursed AS DECIMAL(18,2)) AS TotalDisbursed,
        CAST(@TotalOutstanding AS DECIMAL(18,2)) AS TotalOutstanding,
        CAST(@TodayCollection AS DECIMAL(18,2)) AS TodayCollection,
        ISNULL(@TodayColCount, 0) AS TodayColCount,
        CAST(@MonthlyCollection AS DECIMAL(18,2)) AS MonthlyCollection,
        CAST(@TodaySavings AS DECIMAL(18,2)) AS TodaySavings,
        CAST(@TotalSavings AS DECIMAL(18,2)) AS TotalSavings,
        CAST(@TotalSavingsDeposits AS DECIMAL(18,2)) AS TotalSavingsDeposits,
        CAST(@TotalSavingsWithdrawals AS DECIMAL(18,2)) AS TotalSavingsWithdrawals,
        ISNULL(@OverdueInstallmentsCount, 0) AS OverdueInstallmentsCount,
        CAST(@TotalOverdue AS DECIMAL(18,2)) AS TotalOverdue,
        CAST(@Par1Amt AS DECIMAL(18,2)) AS Par1Amt,
        CAST(@Par30Amt AS DECIMAL(18,2)) AS Par30Amt,
        ISNULL(@PendingWithdrawals, 0) AS PendingWithdrawals,
        ISNULL(@PendingKyc, 0) AS PendingKyc,
        CAST(@CashBalance AS DECIMAL(18,2)) AS CashBalance,
        CAST(@BankBalance AS DECIMAL(18,2)) AS BankBalance,
        CAST(@NetSurplus AS DECIMAL(18,2)) AS NetSurplus,
        CAST(CASE WHEN ABS(@RawTrialDiff) < 0.01 THEN 1 ELSE 0 END AS BIT) AS IsTrialBalanced;
END
GO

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
        ISNULL((
            SELECT SUM(c.TotalPaid)
            FROM dbo.LoanCollections c
            INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0
            WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.Status = 0
              AND (@BranchId IS NULL OR c.BranchId = @BranchId)
              AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
              AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
              AND c.CollectionDate >= m.MStart AND c.CollectionDate <= EOMONTH(m.MStart)
        ), 0) AS Collected,
        ISNULL((
            SELECT SUM(l.ApprovedAmount)
            FROM dbo.Loans l
            WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId
              AND l.DisbursedDate IS NOT NULL
              AND (@BranchId IS NULL OR l.BranchId = @BranchId)
              AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
              AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
              AND l.DisbursedDate >= m.MStart AND l.DisbursedDate <= EOMONTH(m.MStart)
        ), 0) AS Disbursed,
        ISNULL((
            SELECT SUM(st.Amount)
            FROM dbo.SavingsTransactions st
            WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId AND st.Type = 0
              AND (@BranchId IS NULL OR st.BranchId = @BranchId)
              AND st.TransactionDate >= m.MStart AND st.TransactionDate <= EOMONTH(m.MStart)
        ), 0) AS SavingsDeposits,
        ISNULL((
            SELECT SUM(st.Amount)
            FROM dbo.SavingsTransactions st
            WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId AND st.Type = 1
              AND (@BranchId IS NULL OR st.BranchId = @BranchId)
              AND st.TransactionDate >= m.MStart AND st.TransactionDate <= EOMONTH(m.MStart)
        ), 0) AS SavingsWithdrawals
    FROM Months m
    ORDER BY m.MStart;
END
GO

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
        ISNULL((
            SELECT SUM(l.ApprovedAmount)
            FROM dbo.Loans l
            WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND l.BranchId = b.Id
              AND l.Status IN (5, 6)
              AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
              AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
              AND (@FromDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) >= @FromDate)
              AND (@ToDate IS NULL OR ISNULL(l.DisbursedDate, l.ApplicationDate) <= @ToDate)
        ), 0) AS Disbursed,
        ISNULL((
            SELECT SUM(c.TotalPaid)
            FROM dbo.LoanCollections c
            INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0
            WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.BranchId = b.Id AND c.Status = 0
              AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
              AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
              AND (@FromDate IS NULL OR c.CollectionDate >= @FromDate)
              AND (@ToDate IS NULL OR c.CollectionDate <= @ToDate)
        ), 0) AS Collections,
        ISNULL((
            SELECT SUM(sa.Balance)
            FROM dbo.SavingsAccounts sa
            WHERE sa.IsDeleted = 0 AND sa.TenantId = @TenantId AND sa.BranchId = b.Id
        ), 0) AS Savings
    FROM dbo.Branches b
    WHERE b.IsDeleted = 0
      AND b.TenantId = @TenantId
      AND (@BranchId IS NULL OR b.Id = @BranchId)
    ORDER BY b.BranchCode;
END
GO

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

    SELECT TOP (@TopN)
        TxDate,
        RefNo,
        TxType,
        MemberName,
        BranchCode,
        Amount,
        IsInflow
    FROM (
        SELECT
            c.CollectionDate AS TxDate,
            c.ReceiptNo AS RefNo,
            CAST('Loan Collection' AS NVARCHAR(64)) AS TxType,
            ISNULL(m.FullName, '-') AS MemberName,
            ISNULL(b.BranchCode, '-') AS BranchCode,
            c.TotalPaid AS Amount,
            CAST(1 AS BIT) AS IsInflow
        FROM dbo.LoanCollections c
        INNER JOIN dbo.Loans l ON l.Id = c.LoanId AND l.IsDeleted = 0
        LEFT JOIN dbo.Members m ON m.Id = c.MemberId
        LEFT JOIN dbo.Branches b ON b.Id = c.BranchId
        WHERE c.IsDeleted = 0 AND c.TenantId = @TenantId AND c.Status = 0
          AND (@BranchId IS NULL OR c.BranchId = @BranchId)
          AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
          AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
          AND (@FromDate IS NULL OR c.CollectionDate >= @FromDate)
          AND (@ToDate IS NULL OR c.CollectionDate <= @ToDate)

        UNION ALL

        SELECT
            st.TransactionDate AS TxDate,
            st.RefNo AS RefNo,
            CASE st.Type
                WHEN 0 THEN N'Savings Deposit'
                WHEN 1 THEN N'Savings Withdrawal'
                ELSE N'Savings InterestCredit'
            END AS TxType,
            ISNULL(m.FullName, '-') AS MemberName,
            ISNULL(b.BranchCode, '-') AS BranchCode,
            st.Amount AS Amount,
            CAST(CASE WHEN st.Type IN (0, 2) THEN 1 ELSE 0 END AS BIT) AS IsInflow
        FROM dbo.SavingsTransactions st
        LEFT JOIN dbo.Members m ON m.Id = st.MemberId
        LEFT JOIN dbo.Branches b ON b.Id = st.BranchId
        WHERE st.IsDeleted = 0 AND st.TenantId = @TenantId
          AND (@BranchId IS NULL OR st.BranchId = @BranchId)
          AND (@LoanProductId IS NULL) -- only when not filtering by loan product
          AND (@LoanStatus IS NULL)
          AND (@FromDate IS NULL OR st.TransactionDate >= @FromDate)
          AND (@ToDate IS NULL OR st.TransactionDate <= @ToDate)

        UNION ALL

        SELECT
            l.DisbursedDate AS TxDate,
            l.LoanCode AS RefNo,
            CAST('Loan Disbursement' AS NVARCHAR(64)) AS TxType,
            ISNULL(m.FullName, '-') AS MemberName,
            ISNULL(b.BranchCode, '-') AS BranchCode,
            l.NetDisbursedAmount AS Amount,
            CAST(0 AS BIT) AS IsInflow
        FROM dbo.Loans l
        LEFT JOIN dbo.Members m ON m.Id = l.MemberId
        LEFT JOIN dbo.Branches b ON b.Id = l.BranchId
        WHERE l.IsDeleted = 0 AND l.TenantId = @TenantId AND l.DisbursedDate IS NOT NULL
          AND (@BranchId IS NULL OR l.BranchId = @BranchId)
          AND (@LoanProductId IS NULL OR l.LoanProductId = @LoanProductId)
          AND (@LoanStatus IS NULL OR l.Status = @LoanStatus)
          AND (@FromDate IS NULL OR l.DisbursedDate >= @FromDate)
          AND (@ToDate IS NULL OR l.DisbursedDate <= @ToDate)
    ) t
    ORDER BY TxDate DESC, RefNo DESC;
END
GO
