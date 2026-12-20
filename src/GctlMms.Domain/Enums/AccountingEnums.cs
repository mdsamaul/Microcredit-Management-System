namespace GctlMms.Domain.Enums;

public enum AccountCategory
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Income = 4,
    Expense = 5
}

public enum VoucherType
{
    RV = 1, // Receipt Voucher
    PV = 2, // Payment Voucher
    JV = 3, // Journal Voucher
    CV = 4  // Contra Voucher
}

public enum VoucherStatus
{
    Posted = 0,
    Reversed = 1,
    Draft = 2
}
