using System.Security.Claims;
using System.Text.Json;
using Api.Services;
using Domain.Models.Developer;
using Domain.Models.Roles;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Api.Security;

/// <summary>Чинний доступ розробника в межах запиту.</summary>
public record ActiveDeveloperGrant(DeveloperGrant Grant, IReadOnlyDictionary<string, string> Permissions);

public static class DeveloperAccess
{
    /// <summary>Заголовок із компанією, дані якої розробник дивиться.</summary>
    public const string Header = "X-Developer-Company";

    private const string ItemKey = "developer-grant";

    public static ActiveDeveloperGrant? DeveloperGrant(this HttpContext context)
        => context.Items.TryGetValue(ItemKey, out var value) ? value as ActiveDeveloperGrant : null;

    /// <summary>
    /// Розробник із чинним доступом працює як адміністратор вибраної компанії — але лише на
    /// дозволених маршрутах (<see cref="AppDeveloperScopeFilter"/>). Без доступу нічого не змінюється.
    /// </summary>
    public class Claims(IHttpContextAccessor accessor, IServiceProvider services) : IClaimsTransformation
    {
        public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            var context = accessor.HttpContext;
            if (context is null || !principal.IsInRole(RoleNames.AppDeveloper)
                || !Guid.TryParse(context.Request.Headers[Header], out var companyId)
                || principal.GetUserId() is not { } userId)
                return principal;

            var db = services.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            var grant = await db.DeveloperGrants.AsNoTracking()
                .Where(g => g.CompanyId == companyId && g.DeveloperUserId == userId
                            && g.RevokedAt == null && g.ExpiresAt > now)
                .OrderByDescending(g => g.ExpiresAt)
                .FirstOrDefaultAsync();
            if (grant is null)
                return principal;

            context.Items[ItemKey] = new ActiveDeveloperGrant(grant,
                JsonSerializer.Deserialize<Dictionary<string, string>>(grant.Permissions) ?? []);

            var clone = principal.Clone();
            var identity = (ClaimsIdentity)clone.Identity!;
            foreach (var claim in identity.FindAll(CurrentTenant.ClaimName).ToList())
                identity.RemoveClaim(claim);
            identity.AddClaim(new Claim(CurrentTenant.ClaimName, companyId.ToString()));
            identity.AddClaim(new Claim(identity.RoleClaimType, RoleNames.Admin));
            return clone;
        }
    }

    /// <summary>Кожна зміна розробника потрапляє в журнал, який бачить власник компанії.</summary>
    public class Audit(ApplicationDbContext db) : IAsyncResourceFilter
    {
        public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
        {
            var executed = await next();
            var http = context.HttpContext;
            if (http.DeveloperGrant() is not { } access
                || HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))
                return;

            db.ChangeTracker.Clear();
            db.DeveloperAudit.Add(new DeveloperAudit
            {
                CompanyId = access.Grant.CompanyId,
                GrantId = access.Grant.Id,
                DeveloperUserId = access.Grant.DeveloperUserId!.Value,
                Method = http.Request.Method,
                Path = http.Request.Path.Value![..Math.Min(500, http.Request.Path.Value!.Length)],
                Status = executed.Exception is null ? http.Response.StatusCode : 500
            });
            await db.SaveChangesAsync();
        }
    }
}
