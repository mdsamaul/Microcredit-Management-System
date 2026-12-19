using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class LoanProductViewModel
{
    public List<LoanProductDetailDto> Products { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public int TotalPages { get; init; } = 1;
    public int TotalProducts { get; init; }
    public int ActiveProducts { get; init; }
    public int WeeklyProducts { get; init; }
    public int MonthlyProducts { get; init; }
    public string? Search { get; init; }
    public bool? IsActive { get; init; }

    public static LoanProductViewModel FromDto(LoanProductListResultDto dto, string? search, bool? isActive) => new()
    {
        Products = dto.Items,
        TotalCount = dto.TotalCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        TotalProducts = dto.TotalProducts,
        ActiveProducts = dto.ActiveProducts,
        WeeklyProducts = dto.WeeklyProducts,
        MonthlyProducts = dto.MonthlyProducts,
        Search = search,
        IsActive = isActive
    };
}
