namespace GctlMms.Domain.Enums;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Accountant = "Accountant";
    public const string LoanOfficer = "LoanOfficer";
    public const string Cashier = "Cashier";
    public const string Member = "Member";

    public static readonly string[] All =
    {
        Admin, Manager, Accountant, LoanOfficer, Cashier, Member
    };
}
