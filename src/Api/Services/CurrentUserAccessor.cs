using System.Security.Claims;
using Api.Security;
using Application.Common.Interfaces;
using Domain.Models.Roles;
using Domain.Models.Users;

namespace Api.Services
{
    public class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor) : ICurrentUser
    {
        public UserId? Id =>
            httpContextAccessor.HttpContext?.User.GetUserId() is { } id ? new UserId(id) : null;

        // Розробник у дозволеній йому компанії діє як її адміністратор: його записи належать компанії,
        // а не стають системними для всіх.
        public string? Role => httpContextAccessor.HttpContext is not { } context ? null
            : context.DeveloperGrant() is not null ? RoleNames.Admin
            : context.User.FindFirstValue(ClaimTypes.Role);

        public UserSessionId? SessionId =>
            httpContextAccessor.HttpContext?.User.GetSessionId() is { } id ? new UserSessionId(id) : null;
    }
}
