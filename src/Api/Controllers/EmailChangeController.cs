using Api.Modules.Errors;
using Api.Security;
using Application.Common.Email;
using Application.Common.Localization;
using Application.Common.Settings;
using Domain.Models.Roles;
using Domain.Models.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers
{
    public record EmailChangeDto(string NewEmail, string CurrentPassword);

    /// <param name="NotDelivered">Сервер у режимі журналу: лист із посиланням нікуди не пішов.</param>
    public record PendingEmailDto(string? PendingEmail, DateTime? ExpiresAt, bool NotDelivered = false);

    /// <summary>
    /// Власна пошта — справа лише самої людини: <c>RequireSelf</c> тут не годиться, бо
    /// пропускає власника й адміністратора.
    /// </summary>
    [ApiController]
    public class EmailChangeController(
        IEmailChange emails, EmailSettings settings, IWebHostEnvironment environment) : ControllerBase
    {
        [HttpGet("users/{id:guid}/email-change")]
        [AllowWithoutSubscription]
        [Authorize]
        public async Task<ActionResult<PendingEmailDto>> Pending(Guid id, CancellationToken cancellationToken)
        {
            if (!Own(id)) return Forbid();
            var pending = await emails.PendingAsync(new UserId(id), cancellationToken);
            return Ok(new PendingEmailDto(pending?.Email, pending?.ExpiresAt, NotDelivered()));
        }

        [Api.Security.NotInShowcase]
        [HttpPost("users/{id:guid}/email-change")]
        [AllowWithoutSubscription]
        [Authorize]
        [EnableRateLimiting(RateLimits.Login)]
        public async Task<ActionResult<PendingEmailDto>> Change(
            Guid id, [FromBody] EmailChangeDto request, CancellationToken cancellationToken)
            => !Own(id)
                ? Forbid()
                : Reply(await emails.RequestAsync(
                    new UserId(id), request.NewEmail, request.CurrentPassword, LinkBase(), cancellationToken));

        [Api.Security.NotInShowcase]
        [HttpPost("users/{id:guid}/email-change/resend")]
        [AllowWithoutSubscription]
        [Authorize]
        [EnableRateLimiting(RateLimits.Login)]
        public async Task<ActionResult<PendingEmailDto>> Resend(Guid id, CancellationToken cancellationToken)
            => !Own(id) ? Forbid() : Reply(await emails.ResendAsync(new UserId(id), LinkBase(), cancellationToken));

        [HttpDelete("users/{id:guid}/email-change")]
        [AllowWithoutSubscription]
        [Authorize]
        public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
        {
            if (!Own(id)) return Forbid();
            await emails.CancelAsync(new UserId(id), cancellationToken);
            return NoContent();
        }

        [HttpGet("email-change/confirm")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.Login)]
        public async Task<ContentResult> ConfirmPage(
            [FromQuery] string token, CancellationToken cancellationToken)
        {
            var (valid, language) = await emails.CheckAsync(token, cancellationToken);
            return Html(valid ? EmailTexts.ConfirmPage(language, token) : EmailTexts.ResultPage(language, false));
        }

        [HttpPost("email-change/confirm")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.Login)]
        public async Task<ContentResult> Confirm([FromForm] string token, CancellationToken cancellationToken)
        {
            var (changed, language) = await emails.ConfirmAsync(token, cancellationToken);
            return Html(EmailTexts.ResultPage(language, changed));
        }

        private bool Own(Guid id) => User.GetUserId() == id;

        // Про налаштування сервера кажемо лише тим, хто працює в панелі; у розробці журнал — норма.
        private bool NotDelivered() =>
            !environment.IsDevelopment() && !settings.UsesSmtp && !User.IsInRole(RoleNames.Worker);

        private ContentResult Html(string page)
        {
            Response.Headers.CacheControl = "no-store";
            return Content(page, "text/html; charset=utf-8");
        }

        private string LinkBase() => $"{Request.Scheme}://{Request.Host}{Request.PathBase}";

        private ActionResult<PendingEmailDto> Reply(EmailChangeResult result)
            => result.Error is { } error
                ? StatusCode(result.Status, ApiError.From(error, result.Status))
                : Ok(new PendingEmailDto(result.Pending!.Email, result.Pending.ExpiresAt, NotDelivered()));
    }
}
