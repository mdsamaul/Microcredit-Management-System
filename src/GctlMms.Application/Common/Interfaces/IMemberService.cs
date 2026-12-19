using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Application.Common.Interfaces;

public interface IMemberService
{
    Task<MemberListResultDto> GetMembersAsync(MemberFilterRequest filter, CancellationToken ct = default);
    Task<List<MemberOptionDto>> GetAccessibleBranchesAsync(CancellationToken ct = default);
    Task<(bool IsBranchLocked, Guid? AssignedBranchId)> GetBranchScopeAsync();
    Task<MemberDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<MemberSamityDto>> GetMemberSamitiesAsync(Guid memberId, CancellationToken ct = default);
    Task<string> ExportCsvAsync(MemberFilterRequest filter, CancellationToken ct = default);
    Task<Guid?> GetLatestMemberIdAsync(CancellationToken ct = default);
    Task<MemberDetailsSnapshot?> GetDetailsSnapshotAsync(Guid id, CancellationToken ct = default);
    Task<MemberSubPageSnapshot> GetSubPageSnapshotAsync(bool orderByVerification = false, CancellationToken ct = default);

    Task<MemberOperationResult> RegisterAsync(RegisterMemberRequest request, string? nomineeSignatureBase64 = null, CancellationToken ct = default);
    Task<MemberOperationResult> UpdateProfileAsync(Guid id, UpdateMemberProfileRequest request, string? nidNumber = null, bool? nidVerified = null, string? nomineeName = null, string? nomineeRelation = null, string? nomineePhone = null, CancellationToken ct = default);
    Task<MemberOperationResult> UpdateNidAsync(Guid id, UpdateMemberNidRequest request, CancellationToken ct = default);
    Task<MemberOperationResult> UpdateNomineeAsync(Guid id, NomineeDto request, string? signatureBase64 = null, bool removeSignature = false, CancellationToken ct = default);
    Task<MemberOperationResult> VerifyKycAsync(Guid id, VerifyMemberKycRequest request, CancellationToken ct = default);
    Task<MemberOperationResult> ChangeStatusAsync(Guid id, ChangeMemberStatusRequest request, CancellationToken ct = default);
}
