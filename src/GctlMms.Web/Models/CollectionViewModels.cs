using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Web.Models;

public sealed class CollectionIndexViewModel
{
    public List<CollectionLoanOptionDto> ActiveLoans { get; init; } = new();
    public List<CollectionReceiptDto> TodayCollections { get; init; } = new();
    public decimal TodayTotal { get; init; }
    public decimal TodayPrincipal { get; init; }
    public decimal TodayInterest { get; init; }
    public int TodayCount { get; init; }
    public string TodayStr { get; init; } = string.Empty;
    public List<CollectorSummaryRow> CollectorReport { get; init; } = new();
    public bool IsBranchLocked { get; init; }
}

public sealed record CollectorSummaryRow(
    string CollectorName,
    int ReceiptCount,
    decimal PrincipalCollected,
    decimal InterestCollected,
    decimal TotalCollected
);

public sealed class CollectionReceiptsViewModel
{
    public List<CollectionReceiptDto> Items { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public int TotalPages { get; init; } = 1;
    public decimal TotalPrincipalCollected { get; init; }
    public decimal TotalInterestCollected { get; init; }
    public decimal TotalPenaltyCollected { get; init; }
    public decimal TotalAmountCollected { get; init; }
    public bool IsBranchLocked { get; init; }
    public Guid? EffectiveBranchId { get; init; }
    public List<LoanOptionDto> Branches { get; init; } = new();
    public List<string> Officers { get; init; } = new();

    public string? Search { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public Guid? BranchId { get; init; }
    public string? Officer { get; init; }
    public string? PaymentMethod { get; init; }
    public CollectionStatus? Status { get; init; }

    public static CollectionReceiptsViewModel FromDto(CollectionHistoryResultDto dto, CollectionFilterRequest filter) => new()
    {
        Items = dto.Items,
        TotalCount = dto.TotalCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        TotalPrincipalCollected = dto.TotalPrincipalCollected,
        TotalInterestCollected = dto.TotalInterestCollected,
        TotalPenaltyCollected = dto.TotalPenaltyCollected,
        TotalAmountCollected = dto.TotalAmountCollected,
        IsBranchLocked = dto.IsBranchLocked,
        EffectiveBranchId = dto.EffectiveBranchId,
        Branches = dto.Branches,
        Officers = dto.Officers,
        Search = filter.Search,
        FromDate = filter.FromDate,
        ToDate = filter.ToDate,
        BranchId = filter.BranchId,
        Officer = filter.Officer,
        PaymentMethod = filter.PaymentMethod,
        Status = filter.Status
    };
}
