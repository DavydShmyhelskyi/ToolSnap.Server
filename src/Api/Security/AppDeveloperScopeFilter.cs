using System.Text.RegularExpressions;
using Application.Common.Developer;
using Domain.Models.Roles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>
/// Розробник застосунку не має доступу до даних компаній (рішення 2, docs/services.md): йому
/// відкриті лише вхід і власний профіль, системні налаштування (ліміт розпізнавань), режим
/// презентації та спільні довідники, якими він керує. Будь-який інший маршрут — 403, навіть якщо фільтр компанії показав
/// би лише його службову компанію.
/// </summary>
public partial class AppDeveloperScopeFilter : IAuthorizationFilter
{
    /// <summary>Маршрути (шаблони), відкриті розробнику застосунку.</summary>
    [GeneratedRegex(
        "^(auth|system|developer|showcase|contours|translations|languages|roles|action-types|photo-types|tool-statuses|vehicle-statuses|brands|models|tool-types|tool-subtypes|location-types|vehicle-brands|vehicle-models|vehicle-categories|vehicle-document-types)(/|$)" +
        @"|^users/\{[^}]+\}/(change-password|fcm-token|email-change(/resend)?)$")]
    public static partial Regex AllowedRoutes();

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || !user.IsInRole(RoleNames.AppDeveloper)) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

        var template = Regex.Replace(
            context.ActionDescriptor.AttributeRouteInfo?.Template?.Trim('/') ?? "", @"\{(\w+)(:[^}]+)?\}", "{$1}");
        // Імпорт дозволяють за видом файлу, а він — значення маршруту, а не частина шаблону.
        if (template.StartsWith("import/{type}/", StringComparison.Ordinal))
            template = template.Replace("{type}", context.RouteData.Values["type"]?.ToString());
        // У вибраній компанії — лише видане її власником компанії; власні маршрути розробника тоді не діють.
        if (context.HttpContext.DeveloperGrant() is { } access)
        {
            if (DeveloperPermissions.Allows(access.Permissions, context.HttpContext.Request.Method, template)) return;
        }
        // Заголовок компанії є, а доступу вже немає (строк минув чи його відкликали): без відмови запис для однієї компанії
        // потрапив би у спільні довідники всіх.
        else if (AllowedRoutes().IsMatch(template)
                 && (!context.HttpContext.Request.Headers.ContainsKey(DeveloperAccess.Header)
                     || context.HttpContext.Request.Method is "GET" or "HEAD"
                     || template.StartsWith("auth/", StringComparison.Ordinal)
                     || template.StartsWith("developer/", StringComparison.Ordinal))) return;

        context.Result = new ObjectResult("Розробнику застосунку дані компаній недоступні.")
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
