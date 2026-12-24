using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Api.Security;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Сервер приймає лише фото JPEG, PNG або WebP за сигнатурою й у межах розміру.</summary>
[Collection(ApiCollection.Name)]
public class PhotoUploadTests(ApiFactory factory)
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static byte[] Jpeg => [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 0, 0, 1];

    private static byte[] Webp => [.. "RIFF"u8, 0x1A, 0, 0, 0, .. "WEBPVP8 "u8, 0, 0, 0, 0];

    [Theory]
    [InlineData("jpeg", "image/jpeg")]
    [InlineData("png", "image/png")]
    [InlineData("webp", "image/webp")]
    public void The_type_comes_from_the_signature(string kind, string expected)
    {
        var bytes = kind switch { "jpeg" => Jpeg, "png" => Png, _ => Webp };

        Assert.Equal(expected, ImageFiles.DetectType(bytes));
    }

    [Fact]
    public void Other_formats_and_empty_or_large_files_are_refused()
    {
        var gif = "GIF89a"u8.ToArray();
        var tiff = new byte[] { 0x49, 0x49, 0x2A, 0x00, 0, 0, 0, 0 };
        var pdf = "%PDF-1.7"u8.ToArray();

        Assert.Null(ImageFiles.DetectType(gif));
        Assert.Null(ImageFiles.DetectType(tiff));
        Assert.Null(ImageFiles.DetectType(pdf));
        Assert.NotNull(ImageFiles.Check(Png, 0));
        Assert.NotNull(ImageFiles.Check(Png, ImageFiles.MaxBytes + 1));
        Assert.Null(ImageFiles.Check(Png, Png.Length));
    }

    private static MultipartFormDataContent Form(byte[] bytes, string declared, string name)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(declared);
        return new MultipartFormDataContent { { file, "file", name } };
    }

    [Fact]
    public async Task The_profile_photo_endpoint_checks_the_signature_not_the_declared_type()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var fake = await company.Client.PostAsync("auth/profile/photo", Form("not an image"u8.ToArray(), "image/jpeg", "a.jpg"));
        var gif = await company.Client.PostAsync("auth/profile/photo", Form("GIF89a......."u8.ToArray(), "image/gif", "a.gif"));
        // Старі застосунки могли не вказувати тип: сигнатура справжня, тож файл приймається.
        var plain = await company.Client.PostAsync("auth/profile/photo", Form(Png, "application/octet-stream", "a.png"));

        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, gif.StatusCode);
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
    }

    [Fact]
    public async Task The_photo_of_a_deleted_person_is_deleted_too()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, client) = await company.AddUserAsync("worker");
        (await client.PostAsync("auth/profile/photo", Form(Png, "image/png", "a.png"))).EnsureSuccessStatusCode();
        bool Kept() => Directory.EnumerateFiles("uploads", "*", SearchOption.AllDirectories)
            .Any(f => f.Contains(worker.Id.ToString()));
        Assert.True(Kept());

        (await company.Client.DeleteAsync($"users/{worker.Id}")).EnsureSuccessStatusCode();

        Assert.False(Kept());
    }

    [Fact]
    public async Task A_phone_action_with_a_fake_photo_is_refused()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var action = new SyncActionDto(Guid.NewGuid(), "tool.return", DateTime.UtcNow, null, null,
            [new SyncFileDto("photo", "p.png", "image/png", Convert.ToBase64String("<script>"u8.ToArray()))]);

        var response = await company.Client.PostAsJsonAsync("sync", new SyncRequestDto(null, [action]));

        var result = Assert.Single((await response.ReadAsync<SyncResponseDto>()).Results);
        Assert.Equal("rejected", result.Status);
        Assert.Equal("file_not_image", result.Code);
    }

    [Fact]
    public async Task A_thumbnail_has_the_same_access_as_its_photo_and_disappears_with_it()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var stranger = await TestCompany.RegisterAsync(factory);
        var original = PhotoReaderTests.Photo(1600, 1200);
        async Task<Guid> FirstAsync(string list) =>
            (await (await company.Client.GetAsync(list)).ReadAsync<List<Listed>>())[0].Id;
        async Task<Guid> CreateAsync(string route, object body) =>
            (await (await company.Client.PostAsJsonAsync(route, body)).ReadAsync<Listed>()).Id;

        var tool = await CreateAsync("tools", new CreateToolDto(
            await CreateAsync("tool-types", new CreateToolTypeDto($"Дриль {Guid.NewGuid():N}")), null, null,
            await FirstAsync("tool-statuses"), null, 100));
        var form = Form(original, "image/jpeg", "a.jpg");
        form.Add(new StringContent(tool.ToString()), "ToolId");
        form.Add(new StringContent((await FirstAsync("photo-types")).ToString()), "PhotoTypeId");
        var photo = await (await company.Client.PostAsync("tool-photos", form)).ReadAsync<Listed>();

        var cover = $"tool-photos/tool/{tool}/cover";
        var full = await company.Client.GetAsync(cover);
        var small = await company.Client.GetAsync($"{cover}?thumb=true");
        var again = await company.Client.GetAsync($"{cover}?thumb=true");
        var foreign = await stranger.Client.GetAsync($"{cover}?thumb=true");
        var listed = await company.Client.GetStringAsync($"tool-photos/tool/{tool}/files?thumb=true");

        Assert.Equal(original, await full.Content.ReadAsByteArrayAsync());
        var thumb = await small.Content.ReadAsByteArrayAsync();
        Assert.Equal("image/jpeg", small.Content.Headers.ContentType?.MediaType);
        Assert.True(thumb.Length < original.Length / 2);
        Assert.Equal(thumb, await again.Content.ReadAsByteArrayAsync());
        Assert.Contains(Convert.ToBase64String(thumb)[..40], listed);
        Assert.Equal(HttpStatusCode.NoContent, foreign.StatusCode);

        var root = Path.GetFullPath("uploads/thumbs/tools");
        bool Kept() => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Any(f => f.Contains(tool.ToString()));
        Assert.True(Kept());
        (await company.Client.DeleteAsync($"tool-photos/{photo.Id}")).EnsureSuccessStatusCode();
        Assert.False(Kept());
    }

    private sealed record Listed(Guid Id);
}
