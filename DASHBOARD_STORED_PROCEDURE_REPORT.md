# DASHBOARD STORED PROCEDURE REPORT — Phase 1

**Script:** `database/sp_Dashboard_Reports.sql`  
**Target Database:** `GctlMmsDb` (`192.168.0.221,1433`)

## Stored Procedures Created & Deployed

1. **`dbo.sp_Dashboard_GetSummary`**
   - **Parameters:** `@TenantId UNIQUEIDENTIFIER`, `@BranchId UNIQUEIDENTIFIER = NULL`, `@FromDate DATE = NULL`, `@ToDate DATE = NULL`, `@LoanProductId UNIQUEIDENTIFIER = NULL`, `@LoanStatus INT = NULL`, `@Today DATE = NULL`
   - **Logic:** Aggregates `Members` (Total, Active, Inactive, Pending KYC), `Samities` (Total Active Groups), `Loans` + `LoanScheduleItems` (via `SchedAgg` CTE grouped by `LoanId` to avoid duplicate counting for `TotalDisbursed`, `TotalOutstanding`, `TotalOverdue`, `OverdueInstallmentsCount`, `Par1Amt`, `Par30Amt`), `LoanCollections` (`TodayCollection`, `TodayColCount`, `MonthlyCollection`), `SavingsAccounts` + `SavingsTransactions` + `SavingsWithdrawalRequests`, and `VoucherLines` (`Status IN (0, 1)` for Cash `1010`, Bank `1020`, `NetSurplus`, and `IsTrialBalanced`).
2. **`dbo.sp_Dashboard_GetChartTrends`**
   - **Parameters:** `@TenantId`, `@BranchId`, `@LoanProductId`, `@LoanStatus`, `@EndDate`
   - **Logic:** Returns a 6-month series (`MonthLabel`, `Collected`, `Disbursed`, `SavingsDeposits`, `SavingsWithdrawals`).
3. **`dbo.sp_Dashboard_GetBranchPerformance`**
   - **Parameters:** `@TenantId`, `@BranchId`, `@FromDate`, `@ToDate`, `@LoanProductId`, `@LoanStatus`
   - **Logic:** Returns per-branch `BranchName`, `Disbursed`, `Collections`, and `Savings`.
4. **`dbo.sp_Dashboard_GetRecentActivities`**
   - **Parameters:** `@TenantId`, `@BranchId`, `@FromDate`, `@ToDate`, `@LoanProductId`, `@LoanStatus`, `@TopN = 8`
   - **Logic:** Returns top `@TopN` chronological `UNION ALL` of posted `LoanCollections`, `SavingsTransactions`, and disbursed `Loans`.
