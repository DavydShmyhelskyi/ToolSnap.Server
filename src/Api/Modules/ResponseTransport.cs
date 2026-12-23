using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.ResponseCompression;

namespace Api.Modules;

/// <summary>Стиснення відповідей і довідники без повторного завантаження.</summary>
public static partial class ResponseTransport
{
    /// <summary>
    /// Відповіді з токенами, кодами й тимчасовими паролями не стискаємо: за розміром стиснутої
    /// відповіді такий секрет можна вгадувати (BREACH).
    /// </summary>
    [GeneratedRegex("^/(auth|users|developer|developer-access|email-change|import|sync/review)(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex WithSecrets();

    /// <summary>Довідники: великі відносно змін і потрібні майже кожній сторінці панелі. Словник перекладів має власний ETag.</summary>
    [GeneratedRegex("^/(roles|action-types|photo-types|tool-statuses|vehicle-statuses|brands|models|tool-types|tool-subtypes|location-types|vehicle-brands|vehicle-models|vehicle-categories|vehicle-document-types|contours|languages)(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Dictionaries();

    public static void AddResponseTransport(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = ["application/json", "application/problem+json"];
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.AddSingleton<IResponseCompressionProvider, ListCompression>();
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
    }

    /// <summary>
    /// Типово відповідь із Content-Range не стискається: для шматка файлу зсуви б не збіглися. У наших
    /// списках там кількість записів («items 0-49/1200»), тож стискати можна.
    /// </summary>
    private sealed class ListCompression(
        IServiceProvider services, Microsoft.Extensions.Options.IOptions<ResponseCompressionOptions> options)
        : ResponseCompressionProvider(services, options)
    {
        public override bool ShouldCompressResponse(HttpContext context)
        {
            var headers = context.Response.Headers;
            var range = headers.ContentRange;
            if (!range.ToString().StartsWith("items ", StringComparison.Ordinal))
                return base.ShouldCompressResponse(context);

            headers.Remove("Content-Range");
            var should = base.ShouldCompressResponse(context);
            headers.ContentRange = range;
            return should;
        }
    }

    public static void UseResponseTransport(this IApplicationBuilder app)
    {
        app.UseWhen(context => !WithSecrets().IsMatch(context.Request.Path), branch => branch.UseResponseCompression());
        app.UseWhen(context => HttpMethods.IsGet(context.Request.Method) && Dictionaries().IsMatch(context.Request.Path),
            branch => branch.Use(RevalidateAsync));
    }

    /// <summary>
    /// ETag за вмістом. <c>no-cache</c> — браузер щоразу питає, але незмінений довідник отримує як 304
    /// без тіла. Права й компанію перевіряє звичайний запит, тож чужого з кешу не побачити.
    /// </summary>
    private static async Task RevalidateAsync(HttpContext context, RequestDelegate next)
    {
        var body = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        finally
        {
            context.Response.Body = body;
        }

        if (context.Response.StatusCode == StatusCodes.Status200OK && buffer.Length > 0)
        {
            var tag = $"W/\"{Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)), 0, 16)}\"";
            context.Response.Headers.ETag = tag;
            context.Response.Headers.CacheControl = "private, no-cache";
            context.Response.Headers.Append("Vary", "Authorization, X-Showcase-User, X-Developer-Company");
            if (context.Request.Headers.IfNoneMatch.ToString().Split(',').Any(x => x.Trim() == tag))
            {
                context.Response.StatusCode = StatusCodes.Status304NotModified;
                context.Response.ContentLength = null;
                context.Response.ContentType = null;
                return;
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(body, context.RequestAborted);
    }
}
