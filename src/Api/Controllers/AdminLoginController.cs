using Api.Modules.Errors;
using Api.DTOs;
using Api.Security;
using Application.Common.Settings;
using Application.Entities.AdminLogin;
using Application.Entities.Authentication.Commands;
using Domain.Models.Roles;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers
{
    public record AdminLoginMethodsDto(bool Password);

    /// <summary>
    /// Вхід у панель із підтвердженням у телефоні: панель показує код, власник вводить його
    /// в застосунку й підтверджує, після чого панель сама отримує сесію.
    /// </summary>
    [ApiController]
    [Route("auth/admin-login")]
    [AllowWithoutSubscription]
    public class AdminLoginController(
        ISender sender, SessionSettings sessionSettings, AdminLoginSettings settings) : ControllerBase
    {
        /// <summary>Які способи входу є: сторінка входу не показує форму, що завжди відмовить.</summary>
        [HttpGet("methods")]
        [AllowAnonymous]
        public ActionResult<AdminLoginMethodsDto> Methods() => Ok(new AdminLoginMethodsDto(settings.AllowPassword));

        /// <summary>Панель просить код. Секрет, який вона отримує, не збігається з кодом.</summary>
        [HttpPost("request")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.AdminCode)]
        [ProducesResponseType(typeof(AdminLoginStartedDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<AdminLoginStartedDto>> Start(CancellationToken cancellationToken)
        {
            var started = await sender.Send(
                new StartAdminLoginCommand { Browser = Describe(Request.Headers.UserAgent.ToString()) },
                cancellationToken);
            return Ok(new AdminLoginStartedDto(started.Id, started.Code, started.Secret, started.ExpiresAt));
        }

        /// <summary>Панель питає, чи підтвердили. 202 — ще ні; 200 — сесія видана (один раз).</summary>
        [HttpPost("complete")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.AdminPoll)]
        [ProducesResponseType(typeof(AuthenticationResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(AdminLoginPendingDto), StatusCodes.Status202Accepted)]
        public async Task<IActionResult> Complete(
            [FromBody] AdminLoginCompleteDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CompleteAdminLoginCommand
            {
                RequestId = request.RequestId,
                Secret = request.Secret,
                DeviceName = Describe(Request.Headers.UserAgent.ToString())
            }, cancellationToken);

            return result.Match<IActionResult>(
                auth =>
                {
                    RefreshCookie.Write(Response, sessionSettings, auth.RefreshToken, auth.SessionExpiresAt);
                    return Ok(new AuthenticationResponseDto(
                        auth.User.Id.Value, auth.User.FullName, auth.User.Email, auth.User.Role?.Title ?? "User",
                        auth.User.IsActive, auth.User.ConfirmedEmail, auth.AccessToken, null, auth.User.CompanyId,
                        auth.User.MustChangePassword, auth.User.Username, auth.User.Phone));
                },
                error => error switch
                {
                    AdminLoginPendingException => Accepted(new AdminLoginPendingDto("pending")),
                    AdminLoginExpiredException => StatusCode(StatusCodes.Status410Gone, ApiError.From(error)),
                    AdminLoginDeniedException => StatusCode(StatusCodes.Status403Forbidden, ApiError.From(error)),
                    AdminLoginSubscriptionException => StatusCode(StatusCodes.Status402PaymentRequired, ApiError.From(error)),
                    AdminLoginForbiddenException => StatusCode(StatusCodes.Status403Forbidden, ApiError.From(error)),
                    _ => NotFound(ApiError.From(error))
                });
        }

        /// <summary>Застосунок вводить код: у відповідь — звідки й коли його запитано.</summary>
        [NotInShowcase]
        [HttpPost("lookup")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [EnableRateLimiting(RateLimits.AdminLookup)]
        [ProducesResponseType(typeof(AdminLoginInfoDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<AdminLoginInfoDto>> Lookup(
            [FromBody] AdminLoginLookupDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new FindAdminLoginCommand { Code = request.Code ?? "" }, cancellationToken);
            return result.Match<ActionResult<AdminLoginInfoDto>>(
                info => Ok(new AdminLoginInfoDto(info.Id, info.Browser, info.RequestedAt, info.ExpiresAt)),
                error => error is AdminLoginSubscriptionException
                    ? StatusCode(StatusCodes.Status402PaymentRequired, ApiError.From(error))
                    : NotFound(ApiError.From(error)));
        }

        [NotInShowcase]
        [HttpPost("{id:guid}/approve")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) =>
            Review(id, true, cancellationToken);

        [NotInShowcase]
        [HttpPost("{id:guid}/deny")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Deny(Guid id, CancellationToken cancellationToken) =>
            Review(id, false, cancellationToken);

        private async Task<IActionResult> Review(Guid id, bool approve, CancellationToken cancellationToken)
        {
            var result = await sender.Send(
                new ReviewAdminLoginCommand { RequestId = id, Approve = approve }, cancellationToken);
            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error switch
                {
                    AdminLoginSubscriptionException => StatusCode(StatusCodes.Status402PaymentRequired, ApiError.From(error)),
                    AdminLoginForbiddenException => StatusCode(StatusCodes.Status403Forbidden, ApiError.From(error)),
                    _ => NotFound(ApiError.From(error))
                });
        }

        /// <summary>«Chrome · Windows» із User-Agent: власник бачить, звідки просять вхід.</summary>
        public static string Describe(string userAgent)
        {
            var browser = userAgent switch
            {
                _ when userAgent.Contains("Edg/") => "Edge",
                _ when userAgent.Contains("OPR/") => "Opera",
                _ when userAgent.Contains("Firefox/") => "Firefox",
                _ when userAgent.Contains("Chrome/") => "Chrome",
                _ when userAgent.Contains("Safari/") => "Safari",
                _ => "Невідомий браузер"
            };
            var system = userAgent switch
            {
                _ when userAgent.Contains("Windows") => "Windows",
                _ when userAgent.Contains("Android") => "Android",
                _ when userAgent.Contains("iPhone") || userAgent.Contains("iPad") => "iOS",
                _ when userAgent.Contains("Mac OS") => "macOS",
                _ when userAgent.Contains("Linux") => "Linux",
                _ => null
            };
            return system is null ? browser : $"{browser} · {system}";
        }
    }
}
