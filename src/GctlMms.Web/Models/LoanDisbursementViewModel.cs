using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class LoanDisbursementViewModel
{
    public List<LoanDisbursementReadyItemDto> ReadyLoans { get; init; } = new();
    public List<LoanDisbursementHistoryItemDto> HistoryLoans { get; init; } = new();
    public int BlockedUnapprovedCount { get; init; }
    public int TotalHistoryCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public int TotalPages { get; init; } = 1;
    public bool IsBranchLocked { get; init; }
    public Guid? EffectiveBranchId { get; init; }
    public List<LoanOptionDto> Branches { get; init; } = new();

    public string? Search { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public Guid? BranchId { get; init; }
    public string? Method { get; init; }

    public static LoanDisbursementViewModel FromDto(LoanDisbursementPageResultDto dto, LoanDisbursementFilterRequest filter) => new()
    {
        ReadyLoans = dto.ReadyLoans,
        HistoryLoans = dto.HistoryLoans,
        BlockedUnapprovedCount = dto.BlockedUnapprovedCount,
        TotalHistoryCount = dto.TotalHistoryCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        IsBranchLocked = dto.IsBranchLocked,
        EffectiveBranchId = dto.EffectiveBranchId,
        Branches = dto.Branches,
        Search = filter.Search,
        FromDate = filter.FromDate,
        ToDate = filter.ToDate,
        BranchId = filter.BranchId,
        Method = filter.Method
    };
}
