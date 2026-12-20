namespace GctlMms.Domain.Enums;

public enum GroupVerificationStatus
{
    Pending = 0,
    Verified = 1,
    Rejected = 2
}

public enum GroupLoanStatus
{
    Draft = 0,
    Submitted = 1,
    Verified = 2,
    Recommended = 3,
    Approved = 4,
    Returned = 5,
    Rejected = 6,
    Disbursed = 7,
    Closed = 8
}
