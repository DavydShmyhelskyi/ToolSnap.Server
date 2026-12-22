namespace ToolSnap.Detection.Models;

public class ChatWithImagesRequest
{
    public required string Prompt { get; init; }

    public required IReadOnlyList<ImageContent> Images { get; init; }

    /// <summary>Схема відповіді; <c>null</c> — типова, для розпізнавання інструментів.</summary>
    public object? Schema { get; init; }
}

public class ImageContent
{
    public required byte[] Content { get; init; }
    public required string MimeType { get; init; }
    public string? FileName { get; init; }

    /// <summary>Підпис перед зображенням, коли важливо, яке з них яке.</summary>
    public string? Label { get; init; }
}
