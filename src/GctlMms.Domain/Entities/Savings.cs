using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class SavingsAccount : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid MemberId { get; set; }
    public string AccountNo { get; set; } = string.Empty; // e.g., SAV-2026-0001
    public SavingsAccountType AccountType { get; set; } = SavingsAccountType.General;
    public string CollectionFrequency { get; set; } = "Weekly";
    public decimal Balance { get; set; }
    public DateOnly OpenedDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; } = true;

    public Branch? Branch { get; set; }
    public Member? Member { get; set; }
    public ICollection<SavingsTransaction> Transactions { get; set; } = new List<SavingsTransaction>();
}

public class SavingsTransaction : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid SavingsAccountId { get; set; }
    public Guid MemberId { get; set; }
    public string RefNo { get; set; } = string.Empty; // e.g., STX-2026-0001
    public DateOnly TransactionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public SavingsTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string PerformedBy { get; set; } = string.Empty;
    public string? Remarks { get; set; }

    public SavingsAccount? SavingsAccount { get; set; }
    public Member? Member { get; set; }
}

public class SavingsWithdrawalRequest : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid SavingsAccountId { get; set; }
    public Guid MemberId { get; set; }
    public string RequestCode { get; set; } = string.Empty; // e.g., WDR-2026-0001
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public WithdrawalRequestStatus Status { get; set; } = WithdrawalRequestStatus.Pending;
    public string RequestedBy { get; set; } = string.Empty;
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? DisbursedBy { get; set; }
    public DateTime? DisbursedAtUtc { get; set; }
    public string? Remarks { get; set; }

    public SavingsAccount? SavingsAccount { get; set; }
    public Member? Member { get; set; }
}

public class SavingsInterestRun : TenantBaseEntity
{
    public string RunCode { get; set; } = string.Empty; // e.g., INT-2026-0001
    public DateOnly PostingDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal AnnualRatePercent { get; set; }
    public int PeriodMonths { get; set; }
    public int AccountsCredited { get; set; }
    public decimal TotalInterestPosted { get; set; }
    public string PostedBy { get; set; } = string.Empty;
}
