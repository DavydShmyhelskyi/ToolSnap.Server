using Api.DTOs;
using Api.Modules.Errors;
using Api.Security;
using Api.Services;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Application.Entities.Subscriptions.Commands;
using Domain.Models.Subscriptions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("subscription")]
    [AllowWithoutSubscription]
    public class SubscriptionController(
        ISender sender,
        ISubscriptionAccess access,
        IModuleAccess modules,
        ICurrentTenant tenant,
        SubscriptionSettings settings) : ControllerBase
    {
        /// <summary>Стан підписки; його бачить будь-хто з компанії (працівнику теж треба знати про обмеження).</summary>
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(SubscriptionDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<SubscriptionDto>> Get(CancellationToken cancellationToken)
            => Ok(SubscriptionDto.From(
                await access.GetAsync(tenant.CompanyId, cancellationToken),
                settings,
                await modules.EnabledAsync(tenant.CompanyId, cancellationToken)));

        /// <summary>Оплата періоду. Лише власник компанії; суму визначає сервер.</summary>
        [Api.Security.NotInShowcase]
        [HttpPost("pay")]
        [Authorize(Policy = Policies.CompanyOwner)]
        [ProducesResponseType(typeof(SubscriptionDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult<SubscriptionDto>> Pay([FromBody] PayDto request, CancellationToken cancellationToken)
        {
            if (!Enum.TryParse<SubscriptionPeriod>(request.Period, true, out var period)
                || !Enum.IsDefined(period))
                return BadRequest("Період: month, quarter або year.");

            var result = await sender.Send(new PaySubscriptionCommand { Period = period }, cancellationToken);
            var enabled = await modules.EnabledAsync(tenant.CompanyId, cancellationToken);

            return result.Match<ActionResult<SubscriptionDto>>(
                status => Ok(SubscriptionDto.From(status, settings, enabled)),
                error => StatusCode(
                    error is PaymentUnavailableException
                        ? StatusCodes.Status503ServiceUnavailable
                        : StatusCodes.Status402PaymentRequired,
                    error.Message));
        }
    }
}
