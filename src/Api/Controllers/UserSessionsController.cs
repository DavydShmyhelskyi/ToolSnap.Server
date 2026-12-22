using Api.DTOs;
using Api.Modules.Errors;
using Api.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.Users;
using Application.Entities.Users.Commands;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>Пристрої, з яких користувач увійшов.</summary>
    [ApiController]
    [Api.Security.NotInShowcase]
    [Route("users/{id:guid}/sessions")]
    [Authorize]
    public class UserSessionsController(
        ISender sender,
        IUsersQueries users,
        IRolesQueries roles,
        IUserSessionQueries sessions,
        ICurrentUser currentUser)
        : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<UserSessionDto>>> GetAll(
            Guid id,
            CancellationToken cancellationToken)
        {
            // Запит відфільтрований за компанією: чужого користувача тут не знайти.
            var found = await users.GetByIdAsync(new UserId(id), cancellationToken);
            var user = found.MatchUnsafe(u => u, () => null);
            if (user is null) return NotFound();

            if (!currentUser.IsSelf(user)
                && !await currentUser.CanManageAsync(user, roles, cancellationToken))
                return Forbid();

            var active = await sessions.GetActiveByUserAsync(user.Id, cancellationToken);
            return Ok(active
                .Select(s => UserSessionDto.FromDomain(s, User.GetSessionId()))
                .ToList());
        }

        [HttpDelete("{sessionId:guid}")]
        public async Task<IActionResult> Revoke(
            Guid id,
            Guid sessionId,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(
                new RevokeUserSessionCommand { UserId = id, SessionId = sessionId }, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}
