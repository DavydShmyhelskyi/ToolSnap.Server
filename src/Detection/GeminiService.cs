using ToolSnap.Detection.Models;
using Application.Common.Settings;
using Application.Entities.PhotoSessions.Commands;
using MediatR;
using Microsoft.AspNetCore.StaticFiles;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ToolSnap.Detection;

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
            if (image.Label is not null)
                parts.Add(new { text = image.Label });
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
                responseSchema = request.Schema ?? new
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
                                    redFlagged = new { type = "boolean" },
                                    nickname = new { type = "string", nullable = true }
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
        // Обмеження частоти Gemini: черга повторить завдання після Retry-After.
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new GeminiRateLimitedException(
                response.Headers.RetryAfter?.Delta
                ?? (response.Headers.RetryAfter?.Date is { } date ? date - DateTimeOffset.UtcNow : null));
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

    /// <summary>
    /// Розпізнавання вже завантажених фото з готовим промптом (черга розпізнавання сама
    /// читає фото й рахує ключ кешу).
    /// </summary>
    public virtual async Task<ToolDetectionResult> DetectAsync(
        IReadOnlyList<(string FileName, byte[] Content)> photos,
        string prompt,
        CancellationToken cancellationToken = default)
    {
        var request = new ChatWithImagesRequest
        {
            Prompt = prompt,
            Images = photos
                .Select(p => new ImageContent
                {
                    Content = p.Content,
                    MimeType = GetMimeType(p.FileName, p.Content),
                    FileName = p.FileName
                })
                .ToList()
        };

        var rawJson = await ChatWithImagesAsync(request, cancellationToken);
        return ToolDetectionResult.FromGeminiText(rawJson);
    }

    /// <summary>Порівнює фото до й після користування: чи з'явилося нове пошкодження.</summary>
    public virtual async Task<PhotoComparisonResult> CompareAsync(
        IReadOnlyList<(string FileName, byte[] Content)> before,
        IReadOnlyList<(string FileName, byte[] Content)> after,
        CancellationToken cancellationToken = default,
        string? item = null)
    {
        var request = new ChatWithImagesRequest
        {
            // На знімку буває кілька інструментів: порівнюємо лише той, про який ідеться.
            Prompt = item is null
                ? PhotoComparisonResult.Prompt
                : $"{PhotoComparisonResult.Prompt}\nThe item to compare is: {item}. Ignore other items in the images.",
            Schema = PhotoComparisonResult.Schema,
            Images = before.Select(p => (Label: "BEFORE:", Photo: p))
                .Concat(after.Select(p => (Label: "AFTER:", Photo: p)))
                .Select(x => new ImageContent
                {
                    Label = x.Label,
                    Content = x.Photo.Content,
                    MimeType = GetMimeType(x.Photo.FileName, x.Photo.Content),
                    FileName = x.Photo.FileName
                })
                .ToList()
        };
        return PhotoComparisonResult.FromGeminiText(await ChatWithImagesAsync(request, cancellationToken));
    }

    public string ModelName => _settings.Model;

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
                MimeType = GetMimeType(p.FileName, p.Content),
                FileName = p.FileName
            })
            .ToList();

        var request = new ChatWithImagesRequest
        {
            Prompt = prompt,
            Images = images
        };

        var rawJson = await ChatWithImagesAsync(request, cancellationToken);
        return ToolDetectionResult.FromGeminiText(rawJson);
    }

    /// <summary>Тип за вмістом: назву файлу задає клієнт, і вона може бути якою завгодно.</summary>
    public static string GetMimeType(string fileName, byte[] content)
    {
        ReadOnlySpan<byte> head = content.AsSpan(0, Math.Min(12, content.Length));
        if (head.StartsWith<byte>([0xFF, 0xD8, 0xFF])) return "image/jpeg";
        if (head.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47])) return "image/png";
        if (head.Length == 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..].SequenceEqual("WEBP"u8))
            return "image/webp";

        var provider = new FileExtensionContentTypeProvider();
        return provider.TryGetContentType(fileName, out var type)
            ? type
            : "application/octet-stream";
    }
}

/// <summary>Gemini відповів 429: повторити після <see cref="RetryAfter"/> (якщо вказано).</summary>
public class GeminiRateLimitedException(TimeSpan? retryAfter)
    : Exception("Gemini обмежив частоту запитів (429).")
{
    public TimeSpan? RetryAfter { get; } = retryAfter is { } d && d > TimeSpan.Zero ? d : null;
}
