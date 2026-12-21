using GctlMms.Domain.Common;

namespace GctlMms.Domain.Entities;

public class Tenant : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string? MraLicenseNumber { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string CurrencyCode { get; set; } = "BDT";
    public string CurrencySymbol { get; set; } = "৳";
    public string FiscalYear { get; set; } = "FY 2026-27";
    public string? CashGlAccountCode { get; set; }
    public string? CashShortageGlAccountCode { get; set; }
    public string? CashExcessGlAccountCode { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
}
