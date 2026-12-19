using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface ILoanDisbursementService
{
    Task<LoanDisbursementPageResultDto> GetDisbursementPageAsync(LoanDisbursementFilterRequest filter, CancellationToken ct = default);
    Task<LoanDisbursementResult> DisburseAsync(Guid loanId, DisburseLoanRequest request, CancellationToken ct = default);
    Task<LoanSchedulePageResultDto> GetScheduleAsync(Guid? loanId, CancellationToken ct = default);
}
