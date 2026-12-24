using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.Users.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("users")]
    public class UsersController(
        IUsersQueries queries,
        IUserControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<UserDto>>> GetUsers(
            CancellationToken cancellationToken)
        {
            var users = await queries.GetAllAsync(cancellationToken);

            // Логіни, телефон і координати — особисті: працівник бачить лише власні, адміністратор — усі.
            var result = users
                .Select(UserDto.FromDomain)
                .Select(Visible)
                .ToList();

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<UserDto>>(
                userDto => Ok(Visible(userDto)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<UserDto>> Create(
            [FromBody] CreateUserDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateUserCommand
            {
                FullName = request.FullName,
                Username = request.Username,
                Email = request.Email,
                Phone = request.Phone,
                RoleId = request.RoleId,
                IsActive = request.IsActive
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                created => CreatedAtAction(
                    nameof(GetById),
                    new { id = created.User.Id.Value },
                    UserDto.FromDomain(created.User) with { TemporaryPassword = created.TemporaryPassword }),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [RequireSelf(Route = "id")]
        [Authorize]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> Update(
            Guid id,
            [FromBody] UpdateUserDto request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateUserCommand
            {
                UserId = id,
                FullName = request.FullName,
                Email = request.Email,
                Phone = request.Phone,
                Username = request.Username,
                RoleId = request.RoleId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                user => Ok(UserDto.FromDomain(user)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new DeleteUserCommand
            {
                UserId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/confirm-email")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> ConfirmEmail(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new ConfirmEmailCommand
            {
                UserId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                user => Ok(UserDto.FromDomain(user)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/activate")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> Activate(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new ActivateUserCommand
            {
                UserId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                user => Ok(UserDto.FromDomain(user)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/deactivate")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> Deactivate(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new DeactivateUserCommand
            {
                UserId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                user => Ok(UserDto.FromDomain(user)),
                error => error.ToObjectResult());
        }

        [HttpPost("{id:guid}/reset-password")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(TemporaryPasswordDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<TemporaryPasswordDto>> ResetPassword(
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new ResetUserPasswordCommand { UserId = id }, cancellationToken);

            return result.Match<ActionResult<TemporaryPasswordDto>>(
                password => Ok(new TemporaryPasswordDto(password)),
                error => error.ToObjectResult());
        }

        [Api.Security.NotInShowcase]
        [HttpPatch("{id:guid}/change-password")]
        [AllowWithoutSubscription]
        [AllowWithTemporaryPassword]
        [Authorize]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDto>> ChangePassword(
            Guid id,
            [FromBody] ChangePasswordDto request,
            CancellationToken cancellationToken)
        {
            // Чужий пароль скидають окремою дією; тут адміністратор міг би підбирати пароль власника компанії.
            if (User.GetUserId() != id) return RequireSelfAttribute.Forbidden();

            var command = new ChangeUserPasswordCommand
            {
                UserId = id,
                CurrentPassword = request.CurrentPassword,
                NewPassword = request.NewPassword
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<UserDto>>(
                user => Ok(UserDto.FromDomain(user)),
                error => error.ToObjectResult());
        }

        [Api.Security.NotInShowcase]
        [HttpPatch("{id:guid}/fcm-token")]
        [AllowWithoutSubscription]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> SetFcmToken(
            Guid id,
            [FromBody] SetUserFcmTokenDto request,
            CancellationToken cancellationToken)
        {
            // Лише власний телефон: інакше чужі сповіщення пішли б на нього.
            if (User.GetUserId() != id) return RequireSelfAttribute.Forbidden();

            var command = new SetUserFcmTokenCommand
            {
                UserId = id,
                FcmToken = request.FcmToken,
                SessionId = User.GetSessionId()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }

        private UserDto Visible(UserDto dto) =>
            User.CanActFor(dto.Id) ? dto : dto with
            {
                Email = null,
                Username = null,
                Phone = null,
                Latitude = null,
                Longitude = null
            };
    }
}