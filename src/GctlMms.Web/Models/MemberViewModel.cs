using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Web.Models;

public sealed class MemberViewModel
{
    public List<MemberDirectoryItemDto> Members { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public int TotalPages { get; init; } = 1;
    public bool IsBranchLocked { get; init; }
    public Guid? EffectiveBranchId { get; init; }
    public string? Search { get; init; }
    public MemberStatus? Status { get; init; }
    public KycVerificationStatus? VerificationStatus { get; init; }
    public Guid? SamityId { get; init; }
    public List<MemberOptionDto> Branches { get; init; } = new();
    public List<MemberOptionDto> Samities { get; init; } = new();

    public static MemberViewModel FromDto(MemberListResultDto dto, MemberFilterRequest filter) => new()
    {
        Members = dto.Items,
        TotalCount = dto.TotalCount,
        Page = dto.Page,
        PageSize = dto.PageSize,
        TotalPages = dto.TotalPages,
        IsBranchLocked = dto.IsBranchLocked,
        EffectiveBranchId = dto.EffectiveBranchId,
        Search = filter.Search,
        Status = filter.Status,
        VerificationStatus = filter.VerificationStatus,
        SamityId = filter.SamityId,
        Branches = dto.Branches,
        Samities = dto.Samities
    };
}
