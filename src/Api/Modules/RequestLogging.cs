using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Api.Modules;

/// <summary>
/// Номер запиту й один рядок журналу на запит. Номер повертається в заголовку <c>X-Request-Id</c>, тож скаргу
/// людини можна знайти в журналі. Рядок запиту, тіло й заголовки не пишемо: там бувають токени й персональні дані.
/// </summary>
public static partial class RequestLogging
{
    public const string Header = "X-Request-Id";
    public const string Field = "request_id";

    // Номер від клієнта чи проксі беремо лише простий: інакше ним можна підробити рядок журналу.
    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$")]
    private static partial Regex Safe();

    /// <summary>Поза розробкою — JSON; у розробці лишається звичайна консоль, її читає людина.</summary>
    public static void AddApiLogging(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsDevelopment())
        {
            builder.Logging.AddSimpleConsole(options => options.IncludeScopes = false);
            return;
        }

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });
    }

    public static void UseRequestLogging(this WebApplication app) => app.Use(async (context, next) =>
    {
        var given = context.Request.Headers[Header].ToString();
        var id = Safe().IsMatch(given) ? given : Guid.NewGuid().ToString("N");
        context.TraceIdentifier = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = id;
            return Task.CompletedTask;
        });

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Api.Requests");
        using var scope = logger.BeginScope(new Dictionary<string, object> { [Field] = id });
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Телефон утратив зв'язок: це не помилка сервера.
            Write(logger, LogLevel.Information, context, StatusCodes.Status499ClientClosedRequest, started, null);
            throw;
        }
        catch (Exception exception)
        {
            Write(logger, LogLevel.Error, context, StatusCodes.Status500InternalServerError, started, exception);
            throw;
        }

        var status = context.Response.StatusCode;
        var level = status >= 500 ? LogLevel.Error
            : context.Request.Path.StartsWithSegments("/health") ? LogLevel.Debug
            : LogLevel.Information;
        Write(logger, level, context, status, started, null);
    });

    private static void Write(ILogger logger, LogLevel level, HttpContext context, int status, long started,
        Exception? exception)
        // Шаблон маршруту, а не адреса: в адресі бувають логін, пошта чи код.
        => logger.Log(level, exception, "{Method} {Route} -> {Status} за {ElapsedMs} мс",
            context.Request.Method, (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(немає маршруту)",
            status, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
}
