using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class SavingsWorkspaceViewModel
{
    public string ActiveTab { get; set; } = "accounts";
    public Guid? SelectedAccountId { get; set; }
    public string? Search { get; set; }
    public decimal GlSavingsLiability { get; set; }
    public int PendingWithdrawalsCount { get; set; }
    public string OrgName { get; set; } = "GCTL Microcredit Management System";
    public List<SavingsMemberOptionDto> ActiveMembers { get; set; } = new();
    public List<SavingsAccountDto> Accounts { get; set; } = new();
    public List<SavingsWithdrawalRequestDto> Withdrawals { get; set; } = new();
    public List<SavingsTransactionDto> PassbookTransactions { get; set; } = new();
    public List<SavingsTransactionDto> RecentDeposits { get; set; } = new();
    public List<SavingsInterestRunDto> InterestRuns { get; set; } = new();

    public static SavingsWorkspaceViewModel FromDto(SavingsWorkspaceDto dto, string? search = null) => new()
    {
        ActiveTab = dto.ActiveTab,
        SelectedAccountId = dto.SelectedAccountId,
        Search = search,
        GlSavingsLiability = dto.GlSavingsLiability,
        PendingWithdrawalsCount = dto.PendingWithdrawalsCount,
        OrgName = dto.OrgName,
        ActiveMembers = dto.ActiveMembers,
        Accounts = dto.Accounts,
        Withdrawals = dto.Withdrawals,
        PassbookTransactions = dto.PassbookTransactions,
        RecentDeposits = dto.RecentDeposits,
        InterestRuns = dto.InterestRuns
    };
}

public sealed class SavingsStatementViewModel
{
    public SavingsStatementDto Statement { get; set; } = null!;
}

public sealed class SavingsDepositReceiptViewModel
{
    public SavingsDepositReceiptDto Receipt { get; set; } = null!;
}
