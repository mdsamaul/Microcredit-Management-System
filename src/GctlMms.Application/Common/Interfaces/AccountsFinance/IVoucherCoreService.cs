using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public sealed record VoucherValidationResult(
    bool Ok,
    int StatusCode,
    string? Error,
    string Narration,
    string? ReferenceNo,
    decimal TotalDebit,
    decimal TotalCredit,
    List<VoucherLine> Lines);

public interface IVoucherCoreService
{
    Task<VoucherValidationResult> ValidateVoucherRequestAsync(
        CreateVoucherRequest request,
        Guid? excludeVoucherId = null,
        CancellationToken ct = default);

    Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostYearEndClosingVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default);
}
