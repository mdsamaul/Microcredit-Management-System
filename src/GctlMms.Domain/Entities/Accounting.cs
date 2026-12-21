using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class ChartOfAccount : TenantBaseEntity
{
    public string AccountCode { get; set; } = string.Empty; // e.g., 1010, 2010
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public AccountCategory Category { get; set; }
    public bool IsSystemAccount { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<VoucherLine> VoucherLines { get; set; } = new List<VoucherLine>();
}

public class Voucher : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public string VoucherNo { get; set; } = string.Empty; // e.g., RV-2026-0001
    public VoucherType VoucherType { get; set; }
    public DateOnly PostingDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string Narration { get; set; } = string.Empty;
    public string? ReferenceNo { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public VoucherStatus Status { get; set; } = VoucherStatus.Posted;
    public string PostedBy { get; set; } = string.Empty;
    public bool IsYearEndClosing { get; set; } = false;

    public Guid? ReversedVoucherId { get; set; }
    public string? ReversalReason { get; set; }
    public DateTime? ReversedAtUtc { get; set; }

    public Branch? Branch { get; set; }
    public ICollection<VoucherLine> Lines { get; set; } = new List<VoucherLine>();
}

public class VoucherLine : TenantBaseEntity
{
    public Guid VoucherId { get; set; }
    public Guid AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string? Memo { get; set; }

    public Voucher? Voucher { get; set; }
    public ChartOfAccount? Account { get; set; }
}

public class BankAccount : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid ChartOfAccountId { get; set; }
    public string Code { get; set; } = string.Empty; // e.g., BNK-01
    public string BankName { get; set; } = string.Empty;
    public string AccountNo { get; set; } = string.Empty;
    public string BranchSub { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public bool IsActive { get; set; } = true;

    public Branch? Branch { get; set; }
    public ChartOfAccount? ChartOfAccount { get; set; }
    public ICollection<BankTransaction> Transactions { get; set; } = new List<BankTransaction>();
}

public class BankTransaction : TenantBaseEntity
{
    public Guid BankAccountId { get; set; }
    public Guid VoucherId { get; set; }
    public Guid? VoucherLineId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? CounterpartyBankAccountId { get; set; }
    public Guid? ReversedBankTransactionId { get; set; }
    public string TxType { get; set; } = string.Empty; // Deposit, Withdrawal, TransferOut, TransferIn, Reversal
    public DateOnly PostingDate { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public VoucherStatus Status { get; set; } = VoucherStatus.Posted;
    public string Remarks { get; set; } = string.Empty;

    public BankAccount? BankAccount { get; set; }
    public Voucher? Voucher { get; set; }
    public Branch? Branch { get; set; }
    public BankAccount? CounterpartyBankAccount { get; set; }
}
