using Api.Security;
using Application.Common.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    public record ShowcaseUserDto(Guid Id, string FullName, string Role);

    public record ShowcaseDto(DateTime CreatedAt, IReadOnlyList<ShowcaseUserDto> Users)
    {
        public static ShowcaseDto FromDomain(ShowcaseInfo info) =>
            new(info.CreatedAt, info.Users.Select(u => new ShowcaseUserDto(u.Id, u.FullName, u.Role)).ToList());
    }

    /// <param name="Latitude">Де проходить показ: сюди переноситься головний склад презентації.</param>
    /// <param name="Longitude">Довгота того самого місця.</param>
    public record OpenShowcaseDto(double? Latitude, double? Longitude);

    /// <summary>
    /// Режим презентації. Компанію скрізь бере з токена того, хто просить, — параметра з компанією
    /// немає, тож скинути чи відкрити чужу неможливо.
    /// </summary>
    [ApiController]
    [Route("showcase")]
    [Authorize]
    public class ShowcaseController(IShowcase showcase) : ControllerBase
    {
        /// <summary>Наповнює презентацію, якщо її ще немає, і каже, від чийого імені можна показувати.</summary>
        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ShowcaseDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<ShowcaseDto>> Open(OpenShowcaseDto request, CancellationToken cancellationToken)
        {
            var company = HttpContext.RealCompanyId();
            // Наповнення не обриваємо на півдорозі, якщо сторінку закрили.
            var info = await showcase.EnsureAsync(company, CancellationToken.None);
            if (request is { Latitude: { } latitude, Longitude: { } longitude }
                && Math.Abs(latitude) <= 90 && Math.Abs(longitude) <= 180)
                await showcase.MoveHereAsync(company, latitude, longitude, cancellationToken);
            return Ok(ShowcaseDto.FromDomain(info));
        }

        /// <summary>Повертає презентацію до початкового вигляду; справжніх даних не зачіпає.</summary>
        [HttpPost("reset")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ShowcaseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ShowcaseDto>> Reset(CancellationToken cancellationToken)
        {
            var company = HttpContext.RealCompanyId();
            if (await showcase.FindAsync(company, cancellationToken) is null)
                return NotFound("Презентації ще немає.");
            return Ok(ShowcaseDto.FromDomain(await showcase.ResetAsync(company, CancellationToken.None)));
        }
    }
}
