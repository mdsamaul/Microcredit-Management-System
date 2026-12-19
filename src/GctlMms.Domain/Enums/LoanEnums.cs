namespace GctlMms.Domain.Enums;

public enum LoanStatus
{
    Pending = 0,
    Verified = 1,
    Approved = 2,
    Returned = 3,
    Rejected = 4,
    Active = 5,
    Closed = 6,
    WrittenOff = 7
}

public enum InterestMethod
{
    Flat = 0,
    Declining = 1
}

public enum RepaymentMethod
{
    Emi = 0,
    EqualPrincipal = 1
}

public enum InstallmentFrequency
{
    Weekly = 0,
    Monthly = 1,
    Daily = 2
}

public enum HolidayAdjustmentRule
{
    None = 0,
    NextBusinessDay = 1,
    PreviousBusinessDay = 2
}

public enum ScheduleItemStatus
{
    Due = 0,
    Partial = 1,
    Paid = 2,
    Overdue = 3,
    Advance = 4
}

public enum LoanLifecycleRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}
