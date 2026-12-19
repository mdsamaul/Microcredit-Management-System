using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Application.Common.Interfaces;

public interface ILoanApplicationService
{
    Task<LoanApplicationListResultDto> GetApplicationsAsync(LoanApplicationFilterRequest filter, CancellationToken ct = default);
    Task<LoanApplicationDetailDto?> GetDetailsAsync(Guid id, CancellationToken ct = default);
    Task<LoanApplicationFormContextDto> GetApplicationFormContextAsync(CancellationToken ct = default);
    Task<LoanOperationResult> SubmitApplicationAsync(ApplyLoanRequest request, string monthEndRule = "clamp", CancellationToken ct = default);
    Task<LoanOperationResult> VerifyAsync(Guid id, VerifyLoanRequest request, CancellationToken ct = default);
    Task<LoanOperationResult> ReviewAsync(Guid id, ApproveLoanRequest request, CancellationToken ct = default);
}
