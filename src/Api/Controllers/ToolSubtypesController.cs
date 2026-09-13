using Api.DTOs;
using Application.Common.Interfaces.Queries;
using Domain.Models.ToolInfo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Підтипи інструмента (електричний / бензиновий / ручний) — закритий
    /// довідник, який заповнює сидер, тому лише читання.
    /// </summary>
    [ApiController]
    [Route("tool-subtypes")]
    public class ToolSubtypesController(IToolSubtypeQueries queries) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolSubtypeDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolSubtypeDto>>> GetAll(
            CancellationToken cancellationToken)
        {
            var entities = await queries.GetAllAsync(cancellationToken);
            return Ok(entities.Select(ToolSubtypeDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ToolSubtypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolSubtypeDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await queries.GetByIdAsync(new ToolSubtypeId(id), cancellationToken);

            return entity.Match<ActionResult<ToolSubtypeDto>>(
                found => Ok(ToolSubtypeDto.FromDomain(found)),
                () => NotFound());
        }
    }
}
