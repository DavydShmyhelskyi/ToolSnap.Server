using System.Security.Claims;
using Api.Security;
using Application.Common.Interfaces;
using Domain.Models.Users;

namespace Api.Services
{
    public class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor) : ICurrentUser
    {
        public UserId? Id =>
            httpContextAccessor.HttpContext?.User.GetUserId() is { } id ? new UserId(id) : null;

        public string? Role => httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);

        public UserSessionId? SessionId =>
            httpContextAccessor.HttpContext?.User.GetSessionId() is { } id ? new UserSessionId(id) : null;
    }
}
