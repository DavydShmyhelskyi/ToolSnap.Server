using Application.Common.Interfaces.Queries;
using Domain.Models.ToolInfo;
using Microsoft.Extensions.Caching.Memory;

namespace ToolSnap.Detection.Models
{
    public class DetectionPromptBuilder
    {
        // Cache key is company-scoped: each tenant has its own catalog and the
        // queries below are tenant-filtered by the global filter.
        private static readonly TimeSpan PromptCacheTtl = TimeSpan.FromMinutes(5);
        private const int MaxNicknames = 60;

        private readonly IBrandQueries _brandQueries;
        private readonly IModelQueries _modelQueries;
        private readonly IToolTypeQueries _toolTypeQueries;
        private readonly IToolsQueries _toolsQueries;
        private readonly Application.Common.Interfaces.ICurrentTenant _currentTenant;
        private readonly IMemoryCache _cache;

        public DetectionPromptBuilder(
            IBrandQueries brandQueries,
            IModelQueries modelQueries,
            IToolTypeQueries toolTypeQueries,
            IToolsQueries toolsQueries,
            Application.Common.Interfaces.ICurrentTenant currentTenant,
            IMemoryCache cache)
        {
            _brandQueries = brandQueries;
            _modelQueries = modelQueries;
            _toolTypeQueries = toolTypeQueries;
            _toolsQueries = toolsQueries;
            _currentTenant = currentTenant;
            _cache = cache;
        }

        public async Task<string> BuildDetectionPromptAsync(
            CancellationToken cancellationToken)
        {
            var cacheKey = $"gemini:detection-prompt:{_currentTenant.CompanyId}";

            if (!_cache.TryGetValue(cacheKey, out string? prompt) || prompt is null)
            {
                prompt = await BuildFreshPromptAsync(cancellationToken);
                _cache.Set(cacheKey, prompt, PromptCacheTtl);
            }

            // Клички не кешуються: зміну мають бачити всі процеси (API і воркер) одразу.
            return prompt + await BuildNicknameBlockAsync(cancellationToken);
        }

        private async Task<string> BuildNicknameBlockAsync(CancellationToken cancellationToken)
        {
            var tools = await _toolsQueries.GetWithGeminiNicknameAsync(MaxNicknames, cancellationToken);
            if (tools.Count == 0)
                return "";

            var models = (await _modelQueries.GetAllAsync(cancellationToken)).ToDictionary(m => m.Id, m => m.Title);
            var lines = tools.Select(t =>
                $"- {t.Nickname}: {models.GetValueOrDefault(t.ModelId)}"
                + (t.NicknameNote is null ? "" : $"; {t.NicknameNote.ReplaceLineEndings(" ")}"));

            return $@"

Some individual tools have nicknames (nickname: model; distinguishing feature):
{string.Join(Environment.NewLine, lines)}
Set nickname ONLY when the distinguishing feature of exactly one listed tool is clearly
visible; return that nickname exactly as written. Otherwise return null.";
        }

        private async Task<string> BuildFreshPromptAsync(
            CancellationToken cancellationToken)
        {
            var brands = await _brandQueries.GetAllAsync(cancellationToken);
            var models = await _modelQueries.GetAllAsync(cancellationToken);
            var toolTypes = await _toolTypeQueries.GetAllAsync(cancellationToken);
            var stockedBrandIds = (await _toolsQueries.GetUsedBrandIdsAsync(cancellationToken)).ToHashSet();

            // Detection is only used to match against inventory (take/return flows),
            // so models of brands that no stocked tool carries add prompt size without
            // adding matchable candidates. When no tool is stocked yet (fresh install),
            // fall back to the full model list. Generic models are placeholders for
            // "model not recognised" - Gemini must never return them as an answer.
            var relevantModels = (stockedBrandIds.Count == 0
                    ? models
                    : models.Where(m => stockedBrandIds.Contains(m.BrandId)))
                .Where(m => !m.IsGeneric)
                .ToList();

            var brandList = string.Join(", ", brands.Select(b => b.Title));
            var toolTypeList = string.Join(", ", toolTypes.Select(t => t.Title));
            var modelList = BuildModelList(brands, relevantModels);

            var systemPrompt =
$@"Detect tools in the provided images.

Available Brands: {brandList}
Available Models (one line per brand, format 'brand: model1 | model2'):
{modelList}
Available Tool Types: {toolTypeList}

For each detected tool:
- Select toolType ONLY from Available Tool Types.
- Select brand ONLY from Available Brands (or null).
- Select model EXACTLY from Available Models, preferring a model listed
  under the detected brand.
  Return the full model name exactly as written.
  Do not modify or split it. If no exact match is visible, return null.
- Set confidence from 0 to 1.
- Set redFlagged to true if serious damage or safety issues are visible, otherwise false.";

            return systemPrompt;
        }

        // Groups model titles under their brand so Gemini can use brand context
        // to pick the right model. Models without a brand fall under 'unbranded'.
        private static string BuildModelList(
            IReadOnlyList<Brand> brands,
            IReadOnlyList<Model> models)
        {
            if (models.Count == 0)
                return "(none)";

            var brandTitlesById = brands.ToDictionary(b => b.Id, b => b.Title);

            var lines = models
                .GroupBy(m => brandTitlesById.TryGetValue(m.BrandId, out var title)
                    ? title
                    : "unbranded")
                .OrderBy(g => g.Key)
                .Select(g => $"{g.Key}: {string.Join(" | ", g.Select(m => m.Title))}");

            return string.Join(Environment.NewLine, lines);
        }
    }
}