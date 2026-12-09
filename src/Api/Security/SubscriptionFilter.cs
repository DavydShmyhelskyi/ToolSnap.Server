using System.Security.Claims;
using Api.Services;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models.Roles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>Дію можна виконати й без оплаченої підписки (вхід, оплата, власний профіль).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWithoutSubscriptionAttribute : Attribute;

/// <summary>
/// Дію можна виконати й після обмеження доступу: повернення, відповідь на передачу,
/// заправка, квитанція. Нові видачі, передачі й зміни в панелі за замовчуванням заблоковані.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWhenRestrictedAttribute : Attribute;

/// <summary>
/// Підписку перевіряє лише сервер. Без оплати (демо) дані компанії недоступні взагалі;
/// після додаткового місяця лишається перегляд і те, що позначено
/// <see cref="AllowWhenRestrictedAttribute"/>.
/// </summary>
public class SubscriptionFilter(ISubscriptionAccess access, SubscriptionSettings settings)
    : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (!settings.Enforce) return;

        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true) return;

        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any()
            || metadata.OfType<AllowWithoutSubscriptionAttribute>().Any())
            return;

        // Розробник застосунку керує лише спільними довідниками, не даними компаній.
        if (user.IsInRole(RoleNames.AppDeveloper)) return;

        if (!Guid.TryParse(user.FindFirstValue(CurrentTenant.ClaimName), out var companyId)) return;

        var status = await access.GetAsync(companyId, context.HttpContext.RequestAborted);
        switch (status.State)
        {
            case SubscriptionState.Active or SubscriptionState.Grace:
                return;
            case SubscriptionState.Restricted
                when HttpMethods.IsGet(context.HttpContext.Request.Method)
                     || HttpMethods.IsHead(context.HttpContext.Request.Method)
                     || metadata.OfType<AllowWhenRestrictedAttribute>().Any():
                return;
        }

        context.HttpContext.Response.Headers["X-Subscription-State"] = status.State.ToString().ToLowerInvariant();
        context.Result = new ObjectResult(status.State == SubscriptionState.Demo
            ? "Дані компанії доступні після оплати підписки. Поки що працює лише демо."
            : "Підписка закінчилась: нові видачі, передачі й зміни недоступні. Оплатіть, щоб продовжити.")
        {
            StatusCode = StatusCodes.Status402PaymentRequired
        };
    }
}
