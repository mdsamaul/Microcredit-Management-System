using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface ILoanProductService
{
    Task<LoanProductListResultDto> GetProductsAsync(LoanProductFilterRequest filter, CancellationToken ct = default);
    Task<List<LoanProductDetailDto>> GetActiveProductsAsync(CancellationToken ct = default);
    Task<LoanProductDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<LoanProductOperationResult> SaveAsync(SaveLoanProductRequest request, CancellationToken ct = default);
    Task<LoanProductOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default);
    Task<LoanProductOperationResult> DeleteAsync(Guid id, CancellationToken ct = default);
}
