using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IBranchService
{
    Task<BranchListResultDto> GetBranchesAsync(BranchFilterRequest filter, CancellationToken ct = default);
    Task<List<BranchDto>> GetAllAccessibleAsync(CancellationToken ct = default);
    Task<BranchDetailsDto?> GetDetailsAsync(Guid id, CancellationToken ct = default);
    Task<BranchOperationResult> CreateAsync(CreateBranchRequest request, CancellationToken ct = default);
    Task<BranchOperationResult> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken ct = default);
    Task<BranchOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default);
}
