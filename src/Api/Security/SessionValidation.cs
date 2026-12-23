using Application.Common.Interfaces.Queries;
using Domain.Models.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Api.Security
{
    /// <summary>
    /// Токен доступу діє, лише поки жива його сесія: вимкнений працівник чи
    /// пристрій відключається з наступним запитом, а не через годину.
    /// </summary>
    public static class SessionValidation
    {
        public static async Task ValidateAsync(TokenValidatedContext context)
        {
            var userId = context.Principal?.GetUserId();
            var sessionId = context.Principal?.GetSessionId();

            var sessions = context.HttpContext.RequestServices.GetRequiredService<IUserSessionQueries>();

            var mustChangePassword = userId is null || sessionId is null
                ? null
                : await sessions.GetPasswordChangeRequiredAsync(
                    new UserSessionId(sessionId.Value), new UserId(userId.Value),
                    // Роль уже інша — токен застарів: клієнт оновить його й отримає нову.
                    Guid.TryParse(context.Principal?.FindFirst("role_id")?.Value, out var role) ? role : null,
                    context.HttpContext.RequestAborted);

            if (mustChangePassword is null)
                context.Fail("Сесію завершено.");
            else if (mustChangePassword.Value)
                context.HttpContext.Items[TemporaryPasswordFilter.Flag] = true;
        }
    }
}
