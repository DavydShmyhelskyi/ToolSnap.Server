using Api.Services.GemeniAiService.Models;
using Application.Common.Settings;
using Application.Entities.PhotoSessions.Commands;
using MediatR;
using Microsoft.AspNetCore.StaticFiles;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Api.Services.GemeniAiService;

public class GeminiService
{
    private readonly HttpClient _httpClient;
    private readonly GeminiSettings _settings;
    private readonly DetectionPromptBuilder _promptBuilder;
    private readonly IMediator _mediator;

    public GeminiService(
        HttpClient httpClient,
        GeminiSettings settings,
        DetectionPromptBuilder promptBuilder,
        IMediator mediator)
    {
        _httpClient = httpClient;
        _settings = settings;
        _promptBuilder = promptBuilder;
        _mediator = mediator;
    }

    private string GetApiKey()
        => string.IsNullOrWhiteSpace(_settings.ApiKey)
           ? throw new InvalidOperationException("Gemini API key is not configured")
           : _settings.ApiKey;

    // ===== ЄДИНИЙ метод спілкування з Gemini =====
    public async Task<string> ChatWithImagesAsync(
        ChatWithImagesRequest request,
        CancellationToken cancellationToken = default)
    {
        var parts = new List<object>
        {
            new { text = request.Prompt }
        };

        foreach (var image in request.Images)
        {
            parts.Add(new
            {
                inline_data = new
                {
                    mime_type = image.MimeType,
                    data = Convert.ToBase64String(image.Content)
                }
            });
        }

        var body = new
        {
            contents = new[]
         {
            new { parts }
         },
            generationConfig = new
            {
                temperature = 0,
                responseMimeType = "application/json",
                responseSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        detections = new
                        {
                            type = "array",
                            items = new
                            {
                                type = "object",
                                properties = new
                                {
                                    toolType = new { type = "string" },
                                    brand = new { type = "string", nullable = true },
                                    model = new { type = "string", nullable = true },
                                    confidence = new { type = "number" },
                                    redFlagged = new { type = "boolean" }
                                },
                                required = new[]
                         {
                            "toolType",
                            "confidence",
                            "redFlagged"
                        }
                            }
                        }
                    },
                    required = new[] { "detections" }
                }
            }
        };



        var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{_settings.Model}:generateContent");

        httpRequest.Headers.Add("X-goog-api-key", GetApiKey());
        httpRequest.Content = new StringContent(
            JsonSerializer.Serialize(body),
            Encoding.UTF8,
            "application/json");

        var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        return json.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString()
            ?? "No response from Gemini";
    }

    // ===== Бізнес-кейс: детекція інструментів =====
    public async Task<ToolDetectionResult> DetectToolsFromSessionAsync(
        Guid photoSessionId,
        CancellationToken cancellationToken = default)
    {
        var photosResult = await _mediator.Send(
            new GetPhotoFilesBySessionCommand { PhotoSessionId = photoSessionId },
            cancellationToken);

        var photoFiles = photosResult.Match(
            Right: files => files,
            Left: ex => throw new InvalidOperationException($"Failed to retrieve photos: {ex}")
        );

        if (photoFiles.Count == 0)
            throw new InvalidOperationException("No photos found in the session");

        var prompt = await _promptBuilder.BuildDetectionPromptAsync(
            cancellationToken);

        var images = photoFiles
            .Select(p => new ImageContent
            {
                Content = p.Content,
                MimeType = GetMimeType(p.FileName),
                FileName = p.FileName
            })
            .Select(image => DetectionImageOptimizer.Optimize(
                image,
                _settings.MaxImageDimension,
                _settings.ImageJpegQuality))
            .ToList();

        var request = new ChatWithImagesRequest
        {
            Prompt = prompt,
            Images = images
        };

        var rawJson = await ChatWithImagesAsync(request, cancellationToken);
        return ToolDetectionResult.FromGeminiText(rawJson);
    }

    private static string GetMimeType(string fileName)
    {
        var provider = new FileExtensionContentTypeProvider();
        return provider.TryGetContentType(fileName, out var type)
            ? type
            : "application/octet-stream";
    }
}
