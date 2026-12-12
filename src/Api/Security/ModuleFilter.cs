using System.Security.Claims;
using Api.Services;
using Application.Common.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>Маршрути додаткового модуля: діють, лише коли компанія його ввімкнула.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireModuleAttribute(string module) : Attribute
{
    public string Module { get; } = module;
}

/// <summary>
/// Вимкнений модуль для компанії ніби не існує: його маршрути відповідають 404, а не 403,
/// щоб клієнт просто не показував відповідний розділ.
/// </summary>
public class ModuleFilter(IModuleAccess modules) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var required = context.ActionDescriptor.EndpointMetadata.OfType<RequireModuleAttribute>().ToList();
        if (required.Count == 0) return;

        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true) return;

        if (!Guid.TryParse(user.FindFirstValue(CurrentTenant.ClaimName), out var companyId))
        {
            context.Result = new NotFoundResult();
            return;
        }

        foreach (var attribute in required)
        {
            if (!await modules.IsEnabledAsync(companyId, attribute.Module, context.HttpContext.RequestAborted))
            {
                context.Result = new NotFoundObjectResult("Модуль не ввімкнено.");
                return;
            }
        }
    }
}
