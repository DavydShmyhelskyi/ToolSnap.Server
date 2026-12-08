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

            if (userId is null || sessionId is null || !await sessions.IsActiveAsync(
                    new UserSessionId(sessionId.Value), new UserId(userId.Value),
                    context.HttpContext.RequestAborted))
                context.Fail("Сесію завершено.");
        }
    }
}
