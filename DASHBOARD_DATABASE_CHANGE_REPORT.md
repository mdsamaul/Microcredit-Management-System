# DASHBOARD DATABASE CHANGE REPORT — Phase 1

## Schema Changes

- **Table Changes:** None required. All Dashboard metrics (`Members`, `Samities`, `Loans`, `LoanProducts`, `LoanScheduleItems`, `LoanCollections`, `SavingsAccounts`, `SavingsTransactions`, `SavingsWithdrawalRequests`, `ChartOfAccounts`, `Vouchers`, `VoucherLines`, `Branches`, `Tenants`) already exist in `GctlMmsDb`.
- **EF Core Migrations:** None created for Dashboard (Stored Procedure-only deployment, per project rule).
- **Stored Procedure Deployment:** Executed `database/sp_Dashboard_Reports.sql` against `GctlMmsDb` via `sqlcmd` (`Command exited with code 0`).
- **`GCTL_ERP_DB_Swift_2026`:** Untouched.
