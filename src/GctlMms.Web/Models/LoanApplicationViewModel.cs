using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Web.Models;

public sealed class LoanApplicationViewModel
{
    public List<LoanApplicationListItemDto> Applications { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public int TotalPages { get; init; } = 1;
    public bool IsBranchLocked { get; init; }
    public Guid? EffectiveBranchId { get; init; }
    public string? Search { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public Guid? LoanProductId { get; init; }
    public LoanStatus? Status { get; init; }
    public string PageTitle { get; init; } = "Loan Management";
    public List<LoanOptionDto> Branches { get; init; } = new();
    public List<LoanOptionDto> Products { get; init; } = new();

    public static LoanApplicationViewModel FromDto(LoanApplicationListResultDto dto, LoanApplicationFilterRequest filter, string pageTitle) => new()
    {
        Applications = dto.Items,
        TotalCount = dto.TotalCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        IsBranchLocked = dto.IsBranchLocked,
        EffectiveBranchId = dto.EffectiveBranchId,
        Search = filter.Search,
        FromDate = filter.FromDate,
        ToDate = filter.ToDate,
        LoanProductId = filter.LoanProductId,
        Status = filter.Status,
        PageTitle = pageTitle,
        Branches = dto.Branches,
        Products = dto.Products
    };
}
