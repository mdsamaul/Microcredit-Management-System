namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public enum PermissionOperation
{
    View = 1,
    Add = 2,
    Edit = 3,
    Delete = 4,
    Print = 5
}

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(string moduleKey, PermissionOperation operation, CancellationToken ct = default);
}
