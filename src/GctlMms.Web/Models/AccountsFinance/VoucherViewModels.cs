using System.ComponentModel.DataAnnotations;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Web.Models.AccountsFinance;

public class VoucherFilterViewModel
{
    public Guid? BranchId { get; set; }
    public VoucherType? VoucherType { get; set; }
    public VoucherStatus? Status { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;
}

public class VoucherLineInputViewModel
{
    [Required]
    public Guid AccountId { get; set; }

    [Range(0, double.MaxValue)]
    public decimal Debit { get; set; }

    [Range(0, double.MaxValue)]
    public decimal Credit { get; set; }

    [MaxLength(300)]
    public string? Memo { get; set; }
}

public class VoucherFormViewModel
{
    public Guid? DraftId { get; set; }

    [Required]
    public Guid BranchId { get; set; }

    [Required]
    public VoucherType VoucherType { get; set; } = VoucherType.RV;

    public DateOnly? PostingDate { get; set; }

    [Required, MaxLength(500)]
    public string Narration { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? ReferenceNo { get; set; }

    public List<VoucherLineInputViewModel> Lines { get; set; } = new();
    public List<GeneralLedgerAccountSummaryDto> Accounts { get; set; } = new();
    public List<CashBookBranchOptionDto> Branches { get; set; } = new();
    public Guid? SelectedBranchId { get; set; }
}

public class VoucherDetailsViewModel
{
    public VoucherListItemDto? Voucher { get; set; }
    public string OrgName { get; set; } = "Surma Microcredit Management System";
}

public class VoucherListViewModel
{
    public required VoucherRegisterResultDto Register { get; init; }
    public required VoucherFilterViewModel Filter { get; init; }
    public bool CanCreateDraft { get; init; }
    public bool CanEditDraft { get; init; }
    public bool CanPost { get; init; }
    public bool CanReverse { get; init; }
    public string CurrentActor { get; init; } = string.Empty;
}

public class VoucherActionViewModel
{
    public Guid VoucherId { get; set; }
    public string VoucherNo { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "Manual accounting reversal";
}

public class VoucherOperationResultViewModel
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public string? VoucherNo { get; init; }
    public string? ReversingVoucherNo { get; init; }
}

public class VoucherPageViewModel
{
    public required VoucherListViewModel List { get; init; }
    public required VoucherFormViewModel Form { get; init; }
    public VoucherDetailsViewModel Details { get; init; } = new();
    public VoucherActionViewModel Reversal { get; init; } = new();
}
