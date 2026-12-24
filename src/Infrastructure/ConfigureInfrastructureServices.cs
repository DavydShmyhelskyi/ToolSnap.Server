using Application.Common.Interfaces;
using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Services;
using Application.Common.Email;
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
    /// <summary>
    /// Усе для API: база й шифрування, JWT, продюсери сповіщень і очищення журналу; доставка
    /// сповіщень — за прапорцем <c>BackgroundJobs:InProcess</c> (інакше її робить окремий сервіс).
    /// </summary>
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddInfrastructureCore(configuration);
        services.AddAuthenticationServices(configuration);
        services.AddApiBackgroundJobs();
        if (BackgroundJobsInProcess(configuration))
            services.AddInProcessDelivery();
    }

    /// <summary>
    /// База, шифрування, сховище файлів і налаштування сповіщень — без JWT і без фонових
    /// завдань. Цим користуються окремі сервіси (Workers), яким секрет JWT не потрібен.
    /// </summary>
    /// <param name="requireLookupKey">API — <c>true</c>; окремий сервіс може обійтися без ключа пошуку.</param>
    public static void AddInfrastructureCore(this IServiceCollection services, IConfiguration configuration,
        bool requireLookupKey = true)
    {
        services.AddPersistenceServices(configuration, requireLookupKey);
        services.AddFileStorageServices(configuration);
        services.AddNotificationServices(configuration);
    }

    /// <summary><c>BackgroundJobs:InProcess</c>, типово <c>true</c>.</summary>
    public static bool BackgroundJobsInProcess(IConfiguration configuration)
        => (configuration.GetSection(BackgroundJobsSettings.SectionName).Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings()).InProcess;

    private static void AddFileStorageServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(configuration.GetSection(FileStorageSettings.SectionName).Get<FileStorageSettings>()
                              ?? new FileStorageSettings());
        services.AddScoped<IFileStorage, LocalFileStorage>();
        services.AddScoped<IPhotoReader, PhotoReader>();
    }

    private static void AddNotificationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(configuration.GetSection(FirebaseSettings.SectionName).Get<FirebaseSettings>()
                              ?? new FirebaseSettings());
        services.AddScoped<INotificationService, NotificationService>();
        var email = configuration.GetSection(EmailSettings.SectionName).Get<EmailSettings>() ?? new EmailSettings();
        services.AddSingleton(email);
        if (email.UsesSmtp)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LogEmailSender>();
        services.AddScoped<IEmailChange, EmailChangeService>();
        services.AddScoped<IActionEvidence, ActionEvidenceService>();
        services.AddScoped<IDamageReports, DamageReportService>();
        services.AddScoped<IVehicleCondition, VehicleConditionService>();
        services.AddSingleton(configuration.GetSection(AttentionSettings.SectionName).Get<AttentionSettings>()
                              ?? new AttentionSettings());
        services.AddSingleton(configuration.GetSection(NotificationSettings.SectionName).Get<NotificationSettings>()
                              ?? new NotificationSettings());
        services.AddSingleton(configuration.GetSection(ImportSettings.SectionName).Get<ImportSettings>()
                              ?? new ImportSettings());
        services.AddSingleton(configuration.GetSection(DetectionSettings.SectionName).Get<DetectionSettings>()
                              ?? new DetectionSettings());
        services.AddSingleton(configuration.GetSection(SyncSettings.SectionName).Get<SyncSettings>()
                              ?? new SyncSettings());
        services.AddSingleton(configuration.GetSection(SubscriptionSettings.SectionName).Get<SubscriptionSettings>()
                              ?? new SubscriptionSettings());
        services.AddScoped<ISubscriptionAccess, SubscriptionAccess>();
        services.AddScoped<IModuleAccess, ModuleAccess>();
        services.AddScoped<IPaymentProvider, StubPaymentProvider>();
    }

    /// <summary>
    /// Продюсери сповіщень і очищення журналу лишаються в API, де живуть їхні правила
    /// (docs/services.md). Кілька екземплярів API не дублюють сповіщень: ключ <c>dedup_key</c>.
    /// </summary>
    private static void AddApiBackgroundJobs(this IServiceCollection services)
    {
        services.AddHostedService<DeadlineCheckerJob>();
        services.AddHostedService<SubscriptionReminderJob>();
        services.AddHostedService<SyncJournalCleanupJob>();
    }

    /// <summary>Доставка сповіщень усередині API (як до появи сервісу сповіщень).</summary>
    public static void AddInProcessDelivery(this IServiceCollection services)
    {
        services.AddHostedService<NotificationDispatcherJob>();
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