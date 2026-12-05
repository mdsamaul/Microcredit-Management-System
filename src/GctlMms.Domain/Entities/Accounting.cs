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
