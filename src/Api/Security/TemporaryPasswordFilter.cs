using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>Дію можна виконати й із тимчасовим паролем.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowWithTemporaryPasswordAttribute : Attribute;

/// <summary>
/// Доки тимчасовий пароль не змінено, доступні лише профіль і сама зміна. Перевіряє
/// сервер, тож обійти екран зміни пароля запитами напряму не вийде.
/// </summary>
public class TemporaryPasswordFilter : IAuthorizationFilter
{
    public const string Flag = "password-change-required";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.Items.ContainsKey(Flag)) return;

        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any()
            || metadata.OfType<AllowWithTemporaryPasswordAttribute>().Any())
            return;

        context.Result = new ObjectResult("Спочатку змініть тимчасовий пароль.")
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
