using Api.DTOs;
using Api.Modules.Errors;
using Api.Security;
using Application.Common.Settings;
using Microsoft.AspNetCore.RateLimiting;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.Authentication.Commands;
using Application.Entities.Users.Commands;
using Domain.Models.Roles;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("auth")]
    [AllowWithoutSubscription]
    public class AuthentificationController(
        ISender sender,
        IUsersQueries usersQueries,
        IFileStorage fileStorage,
        SessionSettings sessionSettings) : ControllerBase
    {
        /// <summary>
        /// Register a new user
        /// </summary>
        [HttpPost("register")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.Register)]
        [ProducesResponseType(typeof(AuthenticationResponseDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<AuthenticationResponseDto>> Register(
            [FromBody] RegisterDto request,
            CancellationToken cancellationToken)
        {
            var command = new RegisterCommand
            {
                FullName = request.FullName,
                Email = request.Email,
                Password = request.Password,
                CompanyName = request.CompanyName
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<AuthenticationResponseDto>>(
                authResult => CreatedAtAction(
                    nameof(GetProfile),
                    new { id = authResult.User.Id.Value },
                    new AuthenticationResponseDto(
                        authResult.User.Id.Value,
                        authResult.User.FullName,
                        authResult.User.Email,
                        RoleNames.Owner,
                        authResult.User.IsActive,
                        authResult.User.ConfirmedEmail,
                        authResult.AccessToken,
                        authResult.RefreshToken,
                        authResult.User.CompanyId)),
                error => error.ToObjectResult());
        }

        /// <summary>
        /// Login user
        /// </summary>
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.Login)]
        [ProducesResponseType(typeof(AuthenticationResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<AuthenticationResponseDto>> Login(
            [FromBody] LoginDto request,
            CancellationToken cancellationToken)
        {
            var command = new LoginCommand
            {
                Login = request.Identifier(),
                Password = request.Password,
                Client = request.Client ?? SessionClients.Mobile,
                DeviceName = request.DeviceName ?? Request.Headers.UserAgent.ToString(),
                RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<AuthenticationResponseDto>>(
                authResult => Authenticated(authResult),
                error => error.ToObjectResult());
        }

        /// <summary>
        /// Refresh access token using refresh token
        /// </summary>
        [HttpPost("refresh")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(AuthenticationResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthenticationResponseDto>> Refresh(
            [FromBody] RefreshTokenDto request,
            CancellationToken cancellationToken)
        {
            var fromCookie = string.IsNullOrEmpty(request.RefreshToken);
            var token = fromCookie ? Request.Cookies[RefreshCookie.Name] : request.RefreshToken;
            if (string.IsNullOrEmpty(token)) return Unauthorized();

            var result = await sender.Send(new RefreshTokenCommand { RefreshToken = token }, cancellationToken);

            return result.Match<ActionResult<AuthenticationResponseDto>>(
                authResult => Authenticated(authResult),
                error =>
                {
                    if (fromCookie) RefreshCookie.Delete(Response, sessionSettings);
                    return error.ToObjectResult();
                });
        }

        /// <summary>
        /// Revoke refresh token (logout)
        /// </summary>
        // Без вимоги access-токена: вихід мусить спрацювати й після його
        // закінчення, а володіння refresh-токеном і є доказом права.
        [HttpPost("revoke")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Revoke(
            [FromBody] RefreshTokenDto request,
            CancellationToken cancellationToken)
        {
            var fromCookie = string.IsNullOrEmpty(request.RefreshToken);
            var token = fromCookie ? Request.Cookies[RefreshCookie.Name] : request.RefreshToken;
            if (fromCookie) RefreshCookie.Delete(Response, sessionSettings);
            if (string.IsNullOrEmpty(token)) return NoContent();

            var result = await sender.Send(new RevokeTokenCommand { RefreshToken = token }, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => fromCookie ? NoContent() : error.ToObjectResult());
        }

        /// <summary>
        /// Сесії панелі токен оновлення дістається лише cookie, тож скрипт
        /// сторінки його прочитати не може.
        /// </summary>
        private ActionResult<AuthenticationResponseDto> Authenticated(AuthenticationResult result)
        {
            var admin = result.Client == SessionClients.Admin;
            if (admin)
                RefreshCookie.Write(Response, sessionSettings, result.RefreshToken, result.SessionExpiresAt);

            return Ok(new AuthenticationResponseDto(
                result.User.Id.Value,
                result.User.FullName,
                result.User.Email,
                result.User.Role?.Title ?? "User",
                result.User.IsActive,
                result.User.ConfirmedEmail,
                result.AccessToken,
                admin ? null : result.RefreshToken,
                result.User.CompanyId,
                result.User.MustChangePassword,
                result.User.Username,
                result.User.Phone));
        }

        /// <summary>
        /// Get current user profile (requires authentication)
        /// </summary>
        [HttpGet("profile")]
        [AllowWithTemporaryPassword]
        [Authorize]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<object>> GetProfile(CancellationToken cancellationToken)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
            var fullName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

            // HasPhoto дозволяє панелі одразу показати кнопку «Видалити фото»,
            // не роблячи зайвого запиту за самим файлом.
            var hasPhoto = false;
            var mustChangePassword = false;
            string? username = null;
            string? phone = null;

            if (Guid.TryParse(userId, out var parsedId))
            {
                var user = await usersQueries.GetByIdAsync(new UserId(parsedId), cancellationToken);
                hasPhoto = user.Match(u => u.PhotoFileId is not null, () => false);

                // Імʼя й пошта — з бази: клейм "name" не мапиться в
                // ClaimTypes.Name, а токен ще й пам'ятає старі значення.
                user.IfSome(u => (fullName, email, username, phone, mustChangePassword) =
                    (u.FullName, u.Email, u.Username, u.Phone, u.MustChangePassword));
            }

            return Ok(new
            {
                UserId = userId,
                Email = email,
                FullName = fullName,
                Role = role,
                HasPhoto = hasPhoto,
                Username = username,
                Phone = phone,
                MustChangePassword = mustChangePassword,
                Claims = User.Claims.Select(c => new { c.Type, c.Value })
            });
        }

        /// <summary>Фото профілю поточного користувача.</summary>
        [HttpGet("profile/photo")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetProfilePhoto(CancellationToken cancellationToken)
        {
            var currentId = CurrentUserId();
            if (currentId is null) return Unauthorized();

            var userOption = await usersQueries.GetByIdAsync(currentId, cancellationToken);

            var photo = userOption.MatchUnsafe(u => u.Photo, () => null);
            if (photo is null) return NotFound();

            var content = await fileStorage.ReadAsync(photo.StorageKey, cancellationToken);
            return File(content, photo.ContentType, photo.OriginalName);
        }

        /// <summary>Завантажити або замінити фото профілю.</summary>
        [HttpPost("profile/photo")]
        [ImageUpload]
        [Authorize]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UploadProfilePhoto(
            [FromForm] UploadUserPhotoDto request,
            CancellationToken cancellationToken)
        {
            var currentId = CurrentUserId();
            if (currentId is null) return Unauthorized();

            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");

            if (!request.File.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Only image files are allowed.");

            var command = new SetUserPhotoCommand
            {
                UserId = currentId.Value,
                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = request.File.OpenReadStream()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                user => Ok(new { HasPhoto = user.PhotoFileId is not null }),
                error => error.ToObjectResult());
        }

        /// <summary>Прибрати фото профілю.</summary>
        [HttpDelete("profile/photo")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteProfilePhoto(CancellationToken cancellationToken)
        {
            var currentId = CurrentUserId();
            if (currentId is null) return Unauthorized();

            var result = await sender.Send(
                new RemoveUserPhotoCommand { UserId = currentId.Value }, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }

        /// <summary>Ідентифікатор користувача з JWT поточного запиту.</summary>
        private UserId? CurrentUserId()
        {
            var raw = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(raw, out var id) ? new UserId(id) : null;
        }
    }
}