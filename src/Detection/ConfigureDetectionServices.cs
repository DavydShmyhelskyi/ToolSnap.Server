using Application.Common.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ToolSnap.Detection.Models;

namespace ToolSnap.Detection;

public static class ConfigureDetectionServices
{
    /// <summary>Gemini, промпт із кешем і налаштування — без фонової обробки.</summary>
    public static IServiceCollection AddDetection(this IServiceCollection services, IConfiguration configuration)
    {
        var gemini = configuration.GetSection(GeminiSettings.SectionName).Get<GeminiSettings>() ?? new GeminiSettings();
        if (gemini.TimeoutSeconds is < 10 or > 600)
            throw new InvalidOperationException(
                $"GeminiSettings:TimeoutSeconds має бути від 10 до 600 (зараз {gemini.TimeoutSeconds}).");
        services.TryAddSingleton(gemini);
        services.AddMemoryCache();
        services.AddScoped<DetectionPromptBuilder>();
        // Gemini з кількома фото відповідає довго; обрив — тимчасова помилка, черга повторить.
        services.AddHttpClient<GeminiService>((provider, client) =>
            client.Timeout = TimeSpan.FromSeconds(provider.GetRequiredService<GeminiSettings>().TimeoutSeconds));
        return services;
    }

    /// <summary>Фонова обробка черги розпізнавання в цьому процесі.</summary>
    public static IServiceCollection AddDetectionProcessor(this IServiceCollection services)
    {
        services.AddHostedService<DetectionJobProcessor>();
        return services;
    }
}
