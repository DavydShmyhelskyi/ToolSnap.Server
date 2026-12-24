using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Modules.Commands;
using Domain.Models.Modules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>Додаткові модулі компанії: робочий час, фотозвіт, оренда та експериментальні функції.</summary>
    [ApiController]
    [Route("modules")]
    public class ModulesController(
        ISender sender,
        ICompanyModuleRepository modules,
        ICurrentTenant tenant) : ControllerBase
    {
        /// <summary>Усі модулі з позначкою, чи ввімкнено; бачить будь-хто з компанії.</summary>
        [HttpGet]
        [Authorize]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(IReadOnlyList<CompanyModuleDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<CompanyModuleDto>>> Get(CancellationToken cancellationToken)
        {
            var enabled = (await modules.EnabledAsync(tenant.CompanyId, cancellationToken))
                .ToDictionary(m => m.Module, m => m.EnabledAt);

            return Ok(ModuleNames.All
                .Select(name => new CompanyModuleDto(
                    name, enabled.ContainsKey(name), enabled.TryGetValue(name, out var at) ? at : null,
                    ModuleNames.Experimental.Contains(name)))
                .ToList());
        }

        /// <summary>Увімкнути або вимкнути модуль. Лише власник компанії; вимкнення нічого не видаляє.</summary>
        [HttpPut("{module}")]
        [Authorize(Policy = Policies.CompanyOwner)]
        [ProducesResponseType(typeof(IReadOnlyList<CompanyModuleDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<CompanyModuleDto>>> Set(
            string module,
            [FromBody] SetCompanyModuleDto request,
            CancellationToken cancellationToken)
        {
            if (!ModuleNames.IsKnown(module))
                return NotFound("Невідомий модуль.");

            await sender.Send(new SetCompanyModuleCommand { Module = module, Enabled = request.Enabled },
                cancellationToken);
            return await Get(cancellationToken);
        }
    }
}
