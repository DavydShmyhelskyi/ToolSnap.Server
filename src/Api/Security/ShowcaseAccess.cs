using System.Security.Claims;
using Api.Services;
using Application.Common.Interfaces.Services;
using Domain.Models.Roles;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>
/// Режим презентації: розробник застосунку показує його від імені людини з окремої компанії з
/// прикладами. Сесія лишається його власною, тож вихід із режиму — просто запит без заголовка,
/// а паролів у вигаданих людей немає.
/// </summary>
public static class ShowcaseAccess
{
    /// <summary>
    /// Заголовок із людиною з презентації. Компанії він не вибирає: її сервер виводить із токена,
    /// тому показати можна лише презентацію своєї компанії. Діє тільки для ролі розробника.
    /// </summary>
    public const string Header = "X-Showcase-User";

    private const string RealCompanyKey = "showcase-real-company";
    private const string RefusedKey = "showcase-refused";

    /// <summary>Справжня компанія того, хто робить запит, навіть у режимі презентації.</summary>
    public static Guid RealCompanyId(this HttpContext context) =>
        context.Items.TryGetValue(RealCompanyKey, out var value) && value is Guid id
            ? id
            : Guid.Parse(context.User.FindFirstValue(CurrentTenant.ClaimName)!);

    public static bool InShowcase(this HttpContext context) => context.Items.ContainsKey(RealCompanyKey);

    internal static bool ShowcaseRefused(this HttpContext context) => context.Items.ContainsKey(RefusedKey);

    /// <summary>Підміняє компанію, людину й роль; номер сесії лишається справжнім.</summary>
    public static async Task<ClaimsPrincipal> ApplyAsync(HttpContext context, ClaimsPrincipal principal)
    {
        if (context.InShowcase() || context.ShowcaseRefused()
            || principal.Identity?.IsAuthenticated != true
            || !context.Request.Headers.TryGetValue(Header, out var header)
            || context.GetEndpoint()?.Metadata.GetMetadata<ShowcaseControlAttribute>() is not null)
            return principal;

        // Заголовок є, але режим недоступний — запит відхиляємо (ShowcaseFilter). Виконати його
        // від справжнього імені не можна: дія, задумана для показу, змінила б справжні дані.
        // Роль — справжня, з токена. Разом із заголовком доступу до чужої компанії режим не діє.
        context.Items[RefusedKey] = true;
        if (!principal.IsInRole(RoleNames.AppDeveloper)
            || context.Request.Headers.ContainsKey(DeveloperAccess.Header)
            || !Guid.TryParse(header, out var userId)
            || !Guid.TryParse(principal.FindFirstValue(CurrentTenant.ClaimName), out var company)
            || await context.RequestServices.GetRequiredService<IShowcase>()
                .ResolveAsync(company, userId, context.RequestAborted) is not { } person)
            return principal;

        context.Items.Remove(RefusedKey);
        context.Items[RealCompanyKey] = company;

        var clone = principal.Clone();
        var identity = (ClaimsIdentity)clone.Identity!;
        foreach (var claim in identity.Claims.Where(c =>
                     c.Type is CurrentTenant.ClaimName or ClaimTypes.NameIdentifier or "sub" or ClaimTypes.Name
                         or ClaimTypes.Email
                     || c.Type == identity.RoleClaimType || c.Type == ClaimTypes.Role).ToList())
            identity.RemoveClaim(claim);
        identity.AddClaim(new Claim(CurrentTenant.ClaimName, person.CompanyId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Name, person.User.FullName));
        identity.AddClaim(new Claim(identity.RoleClaimType, person.User.Role));
        return clone;
    }
}

/// <summary>Служба автентифікації приймає лише одне перетворення, тому обидва режими тут.</summary>
public class RequestClaims(IHttpContextAccessor accessor, IServiceProvider services) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        principal = await new DeveloperAccess.Claims(accessor, services).TransformAsync(principal);
        return accessor.HttpContext is { } context
            ? await ShowcaseAccess.ApplyAsync(context, principal)
            : principal;
    }
}

/// <summary>Дія стосується справжнього облікового запису або пристрою, тож у презентації недоступна.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class NotInShowcaseAttribute : Attribute;

/// <summary>
/// Маршрути, що вмикають і скидають саму презентацію: їх викликає розробник від власного імені,
/// навіть якщо клієнт надіслав і заголовок режиму.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ShowcaseControlAttribute : Attribute;

public class ShowcaseFilter : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.ShowcaseRefused())
            context.Result = new ConflictObjectResult("Режим презентації завершено. Увімкніть його знову.");
        else if (http.InShowcase()
                 && context.ActionDescriptor.EndpointMetadata.OfType<NotInShowcaseAttribute>().Any())
            context.Result = new ConflictObjectResult("У режимі презентації ця дія недоступна.");
    }
}
