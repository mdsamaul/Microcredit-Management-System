using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class LoanReschedulingViewModel
{
    public List<LoanLifecycleLoanSummaryDto> EligibleLoans { get; set; } = new();
    public List<RescheduleRequestDto> Requests { get; set; } = new();
    public Guid? SelectedLoanId { get; set; }
    public LoanLifecycleLoanSummaryDto? SelectedLoan { get; set; }
    public bool CanApprove { get; set; }
}

public sealed class LoanWriteOffViewModel
{
    public List<LoanLifecycleLoanSummaryDto> EligibleLoans { get; set; } = new();
    public List<WriteOffRequestDto> Requests { get; set; } = new();
    public Guid? SelectedLoanId { get; set; }
    public LoanLifecycleLoanSummaryDto? SelectedLoan { get; set; }
    public bool CanApprove { get; set; }
}

public sealed class LoanSettlementViewModel
{
    public List<LoanLifecycleLoanSummaryDto> EligibleLoans { get; set; } = new();
    public List<LoanSettlementDto> Settlements { get; set; } = new();
    public List<ClosedLoanSummaryRow> ClosedLoans { get; set; } = new();
    public Guid? SelectedLoanId { get; set; }
}

public sealed record ClosedLoanSummaryRow(
    Guid Id,
    string LoanCode,
    string MemberName,
    decimal ApprovedAmount,
    DateOnly? ClosedDate);

public sealed class LoanSettlementReceiptViewModel
{
    public LoanSettlementDto Settlement { get; set; } = null!;
    public string TenantName { get; set; } = "GCTL Microcredit";
    public string? MraLicense { get; set; }
}
