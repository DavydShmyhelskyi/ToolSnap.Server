using Application.Common.Interfaces;
using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Infrastructure.Authentication;
using Infrastructure.BackgroundJobs;
using Infrastructure.BlobStorage;
using Infrastructure.Persistence;
using Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure;

public static class ConfigureInfrastructureServices
{
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistenceServices(configuration);
        services.AddFileStorageServices();
        services.AddAuthenticationServices(configuration);
        services.AddNotificationServices(configuration);
        services.AddBackgroundJobs();
    }

    private static void AddFileStorageServices(this IServiceCollection services)
    {
        services.AddScoped<IFileStorage, LocalFileStorage>();
    }

    private static void AddNotificationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(configuration.GetSection(FirebaseSettings.SectionName).Get<FirebaseSettings>()
                              ?? new FirebaseSettings());
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton(configuration.GetSection(NotificationSettings.SectionName).Get<NotificationSettings>()
                              ?? new NotificationSettings());
        services.AddSingleton(configuration.GetSection(ImportSettings.SectionName).Get<ImportSettings>()
                              ?? new ImportSettings());
        services.AddSingleton(configuration.GetSection(SyncSettings.SectionName).Get<SyncSettings>()
                              ?? new SyncSettings());
        services.AddSingleton(configuration.GetSection(SubscriptionSettings.SectionName).Get<SubscriptionSettings>()
                              ?? new SubscriptionSettings());
        services.AddScoped<ISubscriptionAccess, SubscriptionAccess>();
        services.AddScoped<IModuleAccess, ModuleAccess>();
        services.AddScoped<IPaymentProvider, StubPaymentProvider>();
    }

    private static void AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddHostedService<DeadlineCheckerJob>();
        services.AddHostedService<NotificationDispatcherJob>();
        services.AddHostedService<SubscriptionReminderJob>();
        services.AddHostedService<SyncJournalCleanupJob>();
    }

    private static void AddAuthenticationServices(this IServiceCollection services, IConfiguration configuration)
    {
        // JWT Settings - bind from appsettings.json
        var jwtSettings = new JwtSettings();
        configuration.GetSection(JwtSettings.SectionName).Bind(jwtSettings);
        
        if (string.IsNullOrEmpty(jwtSettings.Secret))
            throw new InvalidOperationException("JWT settings are not configured in appsettings.json");
        
        services.AddSingleton(jwtSettings);
        
        // JWT Token Generator
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
    }
}