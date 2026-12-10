# DASHBOARD AUDIT REPORT — Phase 1

**Date:** 2026-12-10  
**Branch:** `feature/dashboard-phase-1` (from `dev`)  
**Scope:** Dashboard ONLY (`DashboardController`, `Views/Dashboard/Index.cshtml`, Application/Infrastructure services, SQL Server Stored Procedures)

## Issues Identified During Inspection

1. **Tightly Coupled Controller / Direct DbContext Access**
   - `DashboardController` injected `AppDbContext` directly and loaded full tables (`Members`, `Loans.Include(ScheduleItems)`, `LoanCollections`, `SavingsTransactions`, `VoucherLines`) into memory.
   - All financial, PAR, chart, and pending task calculations lived inside `DashboardController.Index()`.
2. **Missing Clean Architecture Abstractions & ViewModel**
   - No `IDashboardService`, no Dashboard Request/Response DTOs in `GctlMms.Application`, and no `DashboardViewModel` (the Razor view relied on untyped `ViewBag` and inline `(decimal)` casts).
3. **No SQL Server Stored Procedures**
   - All Dashboard aggregations were performed in C# LINQ-to-Objects rather than parameterized SQL Server Stored Procedures.
4. **Reversed Voucher Calculation Bug**
   - `DashboardController` filtered `VoucherLines` with `v.Voucher.Status == VoucherStatus.Posted`, omitting `VoucherStatus.Reversed`. Because reversing a voucher creates an equal-and-opposite `Posted` JV while marking the original `Reversed`, excluding `Reversed` caused reversed amounts to be double-subtracted from Cash (`1010`), Bank (`1020`), `NetSurplus`, and `IsTrialBalanced`.
5. **Broken Navigation Links**
   - `Views/Dashboard/Index.cshtml` linked `View Ledger →` to `AccountingMvc/Vouchers` (which does not exist; valid route is `AccountingMvc/Index?tab=vouchers`).
   - Pending Savings Withdrawal tasks linked to `SavingsMvc/Withdrawals` (valid route is `SavingsMvc/Index?tab=withdraw`).
6. **Missing Branch Isolation & Dynamic Filters**
   - `DashboardController` did not inject `ITenantContext` or restrict branch-scoped roles (`Manager`, `LoanOfficer`, `Cashier`) to their assigned `BranchId`.
   - Hero badge hardcoded `Head Office (All Branches)`.
   - No `Date Range`, `Branch`, `Loan Product`, or `Loan Status` filters, and no external `wwwroot/js/dashboard.js`.
7. **Missing Automated Tests**
   - No `tests/` project existed for Dashboard service, controller, ViewModel, Stored Procedures, or isolation rules.
