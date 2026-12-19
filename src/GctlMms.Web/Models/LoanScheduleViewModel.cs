using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class LoanScheduleViewModel
{
    public Guid LoanId { get; init; }
    public string LoanCode { get; init; } = string.Empty;
    public string MemberCode { get; init; } = string.Empty;
    public string MemberName { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal ApprovedAmount { get; init; }
    public decimal AnnualInterestRate { get; init; }
    public string InterestMethod { get; init; } = string.Empty;
    public string RepaymentMethod { get; init; } = string.Empty;
    public string Frequency { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal TotalPrincipal { get; init; }
    public decimal TotalInterest { get; init; }
    public decimal TotalPayable { get; init; }
    public decimal FirstInstallment { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal TotalOutstanding { get; init; }
    public List<LoanScheduleRowDto> Rows { get; init; } = new();
    public List<LoanScheduleOptionDto> AllLoans { get; init; } = new();

    public static LoanScheduleViewModel FromDto(LoanSchedulePageResultDto dto) => new()
    {
        LoanId = dto.LoanId ?? Guid.Empty,
        LoanCode = dto.LoanCode,
        MemberCode = dto.MemberCode,
        MemberName = dto.MemberName,
        ProductName = dto.ProductName,
        ApprovedAmount = dto.ApprovedAmount,
        AnnualInterestRate = dto.AnnualInterestRate,
        InterestMethod = dto.InterestMethod,
        RepaymentMethod = dto.RepaymentMethod,
        Frequency = dto.Frequency,
        Status = dto.Status,
        TotalPrincipal = dto.TotalPrincipal,
        TotalInterest = dto.TotalInterest,
        TotalPayable = dto.TotalPayable,
        FirstInstallment = dto.FirstInstallment,
        TotalPaid = dto.TotalPaid,
        TotalOutstanding = dto.TotalOutstanding,
        Rows = dto.Rows,
        AllLoans = dto.AllLoans
    };
}
