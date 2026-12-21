using GctlMms.Application.Common.Interfaces.AccountsFinance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GctlMms.Web.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : TypeFilterAttribute
{
    public RequirePermissionAttribute(string moduleKey, PermissionOperation operation)
        : base(typeof(RequirePermissionFilter))
    {
        Arguments = new object[] { moduleKey, operation };
    }

    private sealed class RequirePermissionFilter : IAsyncAuthorizationFilter
    {
        private readonly string _moduleKey;
        private readonly PermissionOperation _operation;
        private readonly IPermissionService _permissions;

        public RequirePermissionFilter(string moduleKey, PermissionOperation operation, IPermissionService permissions)
        {
            _moduleKey = moduleKey;
            _operation = operation;
            _permissions = permissions;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            if (!await _permissions.HasPermissionAsync(_moduleKey, _operation, context.HttpContext.RequestAborted))
            {
                context.Result = new ForbidResult();
            }
        }
    }
}
