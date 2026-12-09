using Api.DTOs;
using Api.Security;
using Application.Common.Settings;
using Application.Entities.Imports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Імпорт довідників, локацій, працівників та інструментів з Excel. Файл читає панель
    /// і шле на сервер лише рядки; сервер перевіряє їх сам (клієнту не довіряємо).
    /// Лише власник і адміністратор; при обмеженій підписці імпорт закритий.
    /// </summary>
    [ApiController]
    [Route("import")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public class ImportController(ISender sender, ImportSettings settings) : ControllerBase
    {
        private const long MaxBody = 8 * 1024 * 1024;

        /// <summary>Типи імпорту, їхні колонки й допустимі значення; за ними панель будує вкладки й шаблони.</summary>
        [HttpGet("schemas")]
        [ProducesResponseType(typeof(ImportSchemasDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<ImportSchemasDto>> Schemas(CancellationToken cancellationToken)
        {
            var schemas = await sender.Send(new GetImportSchemasQuery(), cancellationToken);
            return Ok(new ImportSchemasDto(
                settings.MaxRows, settings.MaxFileMegabytes, schemas.Select(ImportSchemaDto.From).ToList()));
        }

        /// <summary>Перевірка без збереження: що буде створено, оновлено, пропущено й які є помилки.</summary>
        [HttpPost("{type}/preview")]
        [RequestSizeLimit(MaxBody)]
        [ProducesResponseType(typeof(ImportResultDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Preview(string type, [FromBody] ImportRequestDto request, CancellationToken cancellationToken) =>
            Run(type, request, commit: false, cancellationToken);

        /// <summary>Імпорт: усе або нічого. Повторний імпорт того самого файлу нічого не змінює.</summary>
        [HttpPost("{type}/commit")]
        [RequestSizeLimit(MaxBody)]
        [ProducesResponseType(typeof(ImportResultDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Commit(string type, [FromBody] ImportRequestDto request, CancellationToken cancellationToken) =>
            Run(type, request, commit: true, cancellationToken);

        private async Task<IActionResult> Run(
            string type, ImportRequestDto request, bool commit, CancellationToken cancellationToken)
        {
            var mode = request.Mode?.ToLowerInvariant() switch
            {
                null or "" or "skip" => ImportMode.Skip,
                "update" => ImportMode.Update,
                _ => (ImportMode?)null
            };
            if (mode is null) return BadRequest("Режим має бути «skip» або «update».");
            if (request.Rows is null || request.Rows.Any(r => r is null || r.Row < 1 || r.Cells is null))
                return BadRequest("Кожен рядок має мати номер і клітинки.");
            if (request.Rows.Select(r => r.Row).Distinct().Count() != request.Rows.Count)
                return BadRequest("Номери рядків повторюються.");

            var result = await sender.Send(new RunImportCommand
            {
                Type = type,
                Rows = request.Rows.Select(r => new ImportRow(r.Row, r.Cells!)).ToList(),
                Mode = mode.Value,
                Commit = commit,
                SkipInvalid = request.SkipInvalid,
                FileHash = request.FileHash
            }, cancellationToken);

            return result.Match<IActionResult>(
                ok => Ok(ImportResultDto.From(ok)),
                error => StatusCode(error.Status, error.Message));
        }
    }
}
