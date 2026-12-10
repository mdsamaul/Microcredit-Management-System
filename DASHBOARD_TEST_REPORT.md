# DASHBOARD TEST REPORT — Phase 1

**Command Executed:** `dotnet test tests\GctlMms.Tests\GctlMms.Tests.csproj`  
**Result:** **Passed! — Failed: 0, Passed: 8, Skipped: 0, Total: 8, Duration: 6 s**

## Test Coverage (`tests/GctlMms.Tests/DashboardTests.cs`)

1. `ResolveDateRange_ComputesExpectedBounds` (`today`, `week`, `all` — 3 theory cases): **PASS**
2. `ResolveDateRange_CustomMonthAndYear_ReturnsExactCalendarBounds`: **PASS**
3. `ViewModel_FromDto_MapsAllFieldsAndJson`: **PASS**
4. `DashboardController_IndexAndGetData_UseServiceAndReturnExpectedResults`: **PASS**
5. `DashboardService_EmptyTenantDataset_ReturnsZeroesSafely`: **PASS**
6. `DashboardService_LiveDatabase_EnforcesBranchAndTenantIsolation` (verifies `Admin` multi-branch vs `LoanOfficer` locked `BranchId` against `GctlMmsDb` Stored Procedures): **PASS**

## Direct Stored Procedure Verification

- Executed `EXEC dbo.sp_Dashboard_GetSummary @TenantId = @tid` via `sqlcmd` on `GctlMmsDb`: returned expected live metrics (`TotalMembers=2`, `ActiveMembers=2`, `TotalGroups=2`, `ActiveLoansCount=1`, `TotalDisbursed=60000.00`, `TotalOutstanding=55399.20`, `MonthlyCollection=5500.80`, `TotalSavings=6000.00`, `CashBalance=491000.00`, `BankBalance=1000000.00`, `NetSurplus=-15000.00`, `IsTrialBalanced=1`).
