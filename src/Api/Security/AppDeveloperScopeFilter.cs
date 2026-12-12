using System.Text.RegularExpressions;
using Domain.Models.Roles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>
/// Розробник застосунку не має доступу до даних компаній (рішення 2, docs/services.md): йому
/// відкриті лише вхід і власний профіль, системні налаштування (ліміт розпізнавань) і спільні
/// довідники, якими він керує. Будь-який інший маршрут — 403, навіть якщо фільтр компанії показав
/// би лише його службову компанію.
/// </summary>
public partial class AppDeveloperScopeFilter : IAuthorizationFilter
{
    /// <summary>Маршрути (шаблони), відкриті розробнику застосунку.</summary>
    [GeneratedRegex(
        "^(auth|system|translations|languages|roles|action-types|photo-types|tool-statuses|vehicle-statuses|brands|models|tool-types|tool-subtypes|location-types|vehicle-brands|vehicle-models|vehicle-categories|vehicle-document-types)(/|$)" +
        @"|^users/\{[^}]+\}/(change-password|fcm-token)$")]
    public static partial Regex AllowedRoutes();

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || !user.IsInRole(RoleNames.AppDeveloper)) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

        var template = context.ActionDescriptor.AttributeRouteInfo?.Template?.Trim('/') ?? "";
        if (AllowedRoutes().IsMatch(template)) return;

        context.Result = new ObjectResult("Розробнику застосунку дані компаній недоступні.")
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
