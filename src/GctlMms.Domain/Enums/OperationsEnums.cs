namespace GctlMms.Domain.Enums;

public enum CashHandoverStage
{
    Submitted = 1,
    CashierReceived = 2,
    ManagerApproved = 3,
    Rejected = 4
}

public enum DiscrepancyResolutionStatus
{
    None = 0,
    PendingReview = 1,
    ResolvedWithoutAdjustment = 2,
    AdjustedViaVoucher = 3
}

public enum DayEndCloseStatus
{
    Open = 0,
    PendingApproval = 1,
    Closed = 2,
    Reopened = 3
}
