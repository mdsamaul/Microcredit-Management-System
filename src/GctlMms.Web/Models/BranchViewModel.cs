using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class BranchViewModel
{
    public List<BranchListItemDto> Branches { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public int TotalPages { get; init; } = 1;
    public int TotalBranches { get; init; }
    public int ActiveBranches { get; init; }
    public int TotalMembers { get; init; }
    public decimal GrossPortfolio { get; init; }
    public bool IsBranchLocked { get; init; }
    public string? Search { get; init; }
    public string? Status { get; init; }

    public static BranchViewModel FromDto(BranchListResultDto dto, string? search, string? status) => new()
    {
        Branches = dto.Items,
        TotalCount = dto.TotalCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        TotalBranches = dto.TotalBranches,
        ActiveBranches = dto.ActiveBranches,
        TotalMembers = dto.TotalMembers,
        GrossPortfolio = dto.GrossPortfolio,
        IsBranchLocked = dto.IsBranchLocked,
        Search = search,
        Status = status
    };
}
