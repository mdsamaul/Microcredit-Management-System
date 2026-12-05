using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record CreateCoaRequest(
    string AccountCode,
    string NameEn,
    string? NameBn,
    AccountCategory Category
);

public record VoucherLineInput(
    Guid AccountId,
    decimal Debit,
    decimal Credit,
    string? Memo = null
);

public record CreateVoucherRequest(
    Guid BranchId,
    VoucherType VoucherType,
    DateOnly? PostingDate,
    string Narration,
    string? ReferenceNo,
    List<VoucherLineInput> Lines
);

public record ReverseVoucherRequest(string Reason);
