using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

using Api.Modules.Errors;

namespace Api.Security
{
    /// <summary>Обмеження частоти входу та реєстрації з однієї адреси.</summary>
    public static class RateLimits
    {
        public const string Login = "login";
        public const string Register = "register";

        /// <summary>Панель просить код: нечасто.</summary>
        public const string AdminCode = "admin-code";

        /// <summary>Панель питає, чи підтвердили (раз на кілька секунд упродовж двох хвилин).</summary>
        public const string AdminPoll = "admin-poll";

        /// <summary>Застосунок вводить код: перебір неможливий.</summary>
        public const string AdminLookup = "admin-lookup";

        public static void AddToolSnapRateLimits(this IServiceCollection services) =>
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)retryAfter.TotalSeconds).ToString();

                    await context.HttpContext.Response.WriteAsJsonAsync(
                        ApiError.From("Забагато спроб. Спробуйте трохи пізніше.",
                            StatusCodes.Status429TooManyRequests), cancellationToken);
                };

                options.AddPerAddress(Login, "RateLimits:LoginPerMinute", 10, TimeSpan.FromMinutes(1));
                options.AddPerAddress(Register, "RateLimits:RegisterPerHour", 5, TimeSpan.FromHours(1));
                options.AddPerAddress(AdminCode, "RateLimits:AdminCodePerMinute", 6, TimeSpan.FromMinutes(1));
                options.AddPerAddress(AdminPoll, "RateLimits:AdminPollPerMinute", 60, TimeSpan.FromMinutes(1));
                options.AddPerAddress(AdminLookup, "RateLimits:AdminLookupPer10Minutes", 8, TimeSpan.FromMinutes(10));
            });

        private static void AddPerAddress(
            this RateLimiterOptions options, string policy, string setting, int fallback, TimeSpan window) =>
            options.AddPolicy(policy, context =>
            {
                var limit = context.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue<int?>(setting) ?? fallback;

                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limit,
                        Window = window,
                        QueueLimit = 0
                    });
            });
    }
}
