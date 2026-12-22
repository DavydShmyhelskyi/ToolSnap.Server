using Application.Common.Interfaces;
using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Infrastructure.Authentication;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Infrastructure.Persistence;

public static class ConfigurePersistenceServices
{
    /// <param name="requireLookupKey">
    /// <c>false</c> — для окремих сервісів, яким досить <c>Encryption:Key</c> (див. docs/services.md).
    /// </param>
    public static void AddPersistenceServices(this IServiceCollection services, IConfiguration configuration,
        bool requireLookupKey = true)
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(configuration.GetConnectionString("DefaultConnection"));
        dataSourceBuilder.EnableDynamicJson();
        var dataSource = dataSourceBuilder.Build();

        services.AddSingleton(requireLookupKey
            ? PersonalDataProtector.FromConfiguration(configuration)
            : PersonalDataProtector.FromConfigurationLookupOptional(configuration));
        services.AddDbContext<ApplicationDbContext>(options => options
            .UseNpgsql(
                dataSource,
                builder => builder.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName))
            .UseSnakeCaseNamingConvention()
            .ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning)));

        services.AddScoped<ApplicationDbContextInitialiser>();
        services.AddScoped<IDictionaryAccess, DictionaryAccess>();
        services.AddScoped<Showcase.ShowcaseSeeder>();
        services.AddSingleton<Application.Common.Interfaces.Services.IShowcase, Showcase.ShowcaseService>();
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddRepositories();
    }

    private static void AddRepositories(this IServiceCollection services)
    {
        //Auth jwt
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddScoped<AdminLoginRepository>();
        services.AddScoped<IAdminLoginRepository>(provider => provider.GetRequiredService<AdminLoginRepository>());
        services.AddScoped<SubscriptionRepository>();
        services.AddScoped<ISubscriptionRepository>(provider => provider.GetRequiredService<SubscriptionRepository>());
        services.AddScoped<WorkShiftRepository>();
        services.AddScoped<IWorkShiftRepository>(provider => provider.GetRequiredService<WorkShiftRepository>());
        services.AddScoped<WorkShiftQueries>();
        services.AddScoped<IWorkShiftQueries>(provider => provider.GetRequiredService<WorkShiftQueries>());
        services.AddScoped<WorkReportRepository>();
        services.AddScoped<IWorkReportRepository>(provider => provider.GetRequiredService<WorkReportRepository>());
        services.AddScoped<WorkReportQueries>();
        services.AddScoped<IWorkReportQueries>(provider => provider.GetRequiredService<WorkReportQueries>());
        services.AddScoped<RentalRepository>();
        services.AddScoped<IRentalRepository>(provider => provider.GetRequiredService<RentalRepository>());
        services.AddScoped<RentalQueries>();
        services.AddScoped<IRentalQueries>(provider => provider.GetRequiredService<RentalQueries>());
        services.AddScoped<CompanyModuleRepository>();
        services.AddScoped<ICompanyModuleRepository>(provider => provider.GetRequiredService<CompanyModuleRepository>());
        services.AddScoped<DetectionJobs>();
        services.AddScoped<IDetectionJobs>(provider => provider.GetRequiredService<DetectionJobs>());
        services.AddScoped<Application.Common.Interfaces.Services.IUserLanguage, Infrastructure.Services.UserLanguage>();
        services.AddScoped<Application.Common.Interfaces.Services.ITransferNotifications,
            Infrastructure.Services.TransferNotifications>();
        services.AddScoped<DetectionLimits>();
        services.AddScoped<IDetectionLimits>(provider => provider.GetRequiredService<DetectionLimits>());
        services.AddScoped<NotificationOutbox>();
        services.AddScoped<INotificationOutbox>(provider => provider.GetRequiredService<NotificationOutbox>());
        services.AddScoped<SyncActionRepository>();
        services.AddScoped<ISyncActionRepository>(provider => provider.GetRequiredService<SyncActionRepository>());
        services.AddScoped<IStatisticsQueries, StatisticsQueries>();
        services.AddScoped<SyncQueries>();
        services.AddScoped<ISyncQueries>(provider => provider.GetRequiredService<SyncQueries>());

        services.AddScoped<UserSessionRepository>();
        services.AddScoped<IUserSessionRepository>(provider => provider.GetRequiredService<UserSessionRepository>());
        services.AddScoped<UserSessionQueries>();
        services.AddScoped<IUserSessionQueries>(provider => provider.GetRequiredService<UserSessionQueries>());

        // Companies (tenant root)
        services.AddScoped<CompaniesRepository>();
        services.AddScoped<ICompaniesRepository>(provider => provider.GetRequiredService<CompaniesRepository>());
        // Locations
        services.AddScoped<LocationsRepository>();
        services.AddScoped<ILocationRepository>(provider => provider.GetRequiredService<LocationsRepository>());
        services.AddScoped<LocationsQueries>();
        services.AddScoped<ILocationsQueries>(provider => provider.GetRequiredService<LocationsQueries>());

        // LocationTypes
        services.AddScoped<LocationTypeRepository>();
        services.AddScoped<ILocationTypeRepository>(provider => provider.GetRequiredService<LocationTypeRepository>());
        services.AddScoped<LocationTypeQueries>();
        services.AddScoped<ILocationTypeQueries>(provider => provider.GetRequiredService<LocationTypeQueries>());

        // ---- Модуль техніки ----
        services.AddScoped<VehicleBrandRepository>();
        services.AddScoped<IVehicleBrandRepository>(p => p.GetRequiredService<VehicleBrandRepository>());
        services.AddScoped<VehicleBrandQueries>();
        services.AddScoped<IVehicleBrandQueries>(p => p.GetRequiredService<VehicleBrandQueries>());

        services.AddScoped<VehicleCategoryRepository>();
        services.AddScoped<IVehicleCategoryRepository>(p => p.GetRequiredService<VehicleCategoryRepository>());
        services.AddScoped<VehicleCategoryQueries>();
        services.AddScoped<IVehicleCategoryQueries>(p => p.GetRequiredService<VehicleCategoryQueries>());

        services.AddScoped<VehicleStatusRepository>();
        services.AddScoped<IVehicleStatusRepository>(p => p.GetRequiredService<VehicleStatusRepository>());
        services.AddScoped<VehicleStatusQueries>();
        services.AddScoped<IVehicleStatusQueries>(p => p.GetRequiredService<VehicleStatusQueries>());

        services.AddScoped<VehicleDocumentTypeRepository>();
        services.AddScoped<IVehicleDocumentTypeRepository>(p => p.GetRequiredService<VehicleDocumentTypeRepository>());
        services.AddScoped<VehicleDocumentTypeQueries>();
        services.AddScoped<IVehicleDocumentTypeQueries>(p => p.GetRequiredService<VehicleDocumentTypeQueries>());

        services.AddScoped<VehicleModelRepository>();
        services.AddScoped<IVehicleModelRepository>(p => p.GetRequiredService<VehicleModelRepository>());
        services.AddScoped<VehicleModelQueries>();
        services.AddScoped<IVehicleModelQueries>(p => p.GetRequiredService<VehicleModelQueries>());

        services.AddScoped<VehicleRepository>();
        services.AddScoped<IVehicleRepository>(p => p.GetRequiredService<VehicleRepository>());
        services.AddScoped<VehicleQueries>();
        services.AddScoped<IVehicleQueries>(p => p.GetRequiredService<VehicleQueries>());

        services.AddScoped<VehiclePhotoRepository>();
        services.AddScoped<IVehiclePhotoRepository>(p => p.GetRequiredService<VehiclePhotoRepository>());
        services.AddScoped<VehiclePhotoQueries>();
        services.AddScoped<IVehiclePhotoQueries>(p => p.GetRequiredService<VehiclePhotoQueries>());

        // Операції техніки читаються через один спільний клас запитів.
        services.AddScoped<VehicleOperationQueries>();
        services.AddScoped<IVehicleOperationQueries>(p => p.GetRequiredService<VehicleOperationQueries>());

        services.AddScoped<VehicleAssignmentRepository>();
        services.AddScoped<IVehicleAssignmentRepository>(p => p.GetRequiredService<VehicleAssignmentRepository>());
        services.AddScoped<VehicleTransferRepository>();
        services.AddScoped<IVehicleTransferRepository>(p => p.GetRequiredService<VehicleTransferRepository>());
        services.AddScoped<VehicleCouplingRepository>();
        services.AddScoped<IVehicleCouplingRepository>(p => p.GetRequiredService<VehicleCouplingRepository>());
        services.AddScoped<VehicleMaintenanceRepository>();
        services.AddScoped<IVehicleMaintenanceRepository>(p => p.GetRequiredService<VehicleMaintenanceRepository>());
        services.AddScoped<VehicleDocumentRepository>();
        services.AddScoped<IVehicleDocumentRepository>(p => p.GetRequiredService<VehicleDocumentRepository>());
        services.AddScoped<FuelLogRepository>();
        services.AddScoped<IFuelLogRepository>(p => p.GetRequiredService<FuelLogRepository>());

        // Tools
        // files: метадані завантажених файлів (спільні для tool_photos і
        // photos_for_detection)
        services.AddScoped<StoredFileRepository>();
        services.AddScoped<IStoredFileRepository>(provider => provider.GetRequiredService<StoredFileRepository>());

        services.AddScoped<ToolsRepository>();
        services.AddScoped<IToolsRepository>(provider => provider.GetRequiredService<ToolsRepository>());
        services.AddScoped<ToolsQueries>();
        services.AddScoped<IToolsQueries>(provider => provider.GetRequiredService<ToolsQueries>());

        // ToolStatuses
        services.AddScoped<ToolStatusRepository>();
        services.AddScoped<IToolStatusRepository>(provider => provider.GetRequiredService<ToolStatusRepository>());
        services.AddScoped<ToolStatusQueries>();
        services.AddScoped<IToolStatusQueries>(provider => provider.GetRequiredService<ToolStatusQueries>());

        // ToolPhotos
        services.AddScoped<ToolPhotosRepository>();
        services.AddScoped<IToolPhotosRepository>(provider => provider.GetRequiredService<ToolPhotosRepository>());
        services.AddScoped<ToolPhotosQueries>();
        services.AddScoped<IToolPhotosQueries>(provider => provider.GetRequiredService<ToolPhotosQueries>());

        // PhotoTypes
        services.AddScoped<PhotoTypeRepository>();
        services.AddScoped<IPhotoTypeRepository>(provider => provider.GetRequiredService<PhotoTypeRepository>());
        services.AddScoped<PhotoTypeQueries>();
        services.AddScoped<IPhotoTypeQueries>(provider => provider.GetRequiredService<PhotoTypeQueries>());

        // ToolAssignments
        services.AddScoped<ToolAssignmentsRepository>();
        services.AddScoped<IToolAssignmentsRepository>(provider => provider.GetRequiredService<ToolAssignmentsRepository>());
        services.AddScoped<ToolAssignmentQueries>();
        services.AddScoped<IToolAssignmentQueries>(provider => provider.GetRequiredService<ToolAssignmentQueries>());

        // Users
        services.AddScoped<IUserDevicesRepository, UserDevicesRepository>();
        services.AddScoped<ISyncJournal, SyncJournal>();
        services.AddScoped<IImportBatchRepository, ImportBatchRepository>();
        services.AddScoped<UsersRepository>();
        services.AddScoped<IUsersRepository>(provider => provider.GetRequiredService<UsersRepository>());
        services.AddScoped<UsersQueries>();
        services.AddScoped<IUsersQueries>(provider => provider.GetRequiredService<UsersQueries>());

        // Roles
        services.AddScoped<RolesRepository>();
        services.AddScoped<IRolesRepository>(provider => provider.GetRequiredService<RolesRepository>());
        services.AddScoped<RolesQueries>();
        services.AddScoped<IRolesQueries>(provider => provider.GetRequiredService<RolesQueries>());

        // ActionTypes
        services.AddScoped<ActionTypeRepository>();
        services.AddScoped<IActionTypeRepository>(provider => provider.GetRequiredService<ActionTypeRepository>());
        services.AddScoped<ActionTypeQueries>();
        services.AddScoped<IActionTypeQueries>(provider => provider.GetRequiredService<ActionTypeQueries>());

        // Brands
        services.AddScoped<BrandRepository>();
        services.AddScoped<IBrandRepository>(provider => provider.GetRequiredService<BrandRepository>());
        services.AddScoped<BrandQueries>();
        services.AddScoped<IBrandQueries>(provider => provider.GetRequiredService<BrandQueries>());

        // Models
        services.AddScoped<ModelRepository>();
        services.AddScoped<IModelRepository>(provider => provider.GetRequiredService<ModelRepository>());
        services.AddScoped<ModelQueries>();
        services.AddScoped<IModelQueries>(provider => provider.GetRequiredService<ModelQueries>());

        // ToolTypes
        services.AddScoped<ToolTypeRepository>();
        services.AddScoped<IToolTypeRepository>(provider => provider.GetRequiredService<ToolTypeRepository>());
        services.AddScoped<ToolTypeQueries>();
        services.AddScoped<IToolTypeQueries>(provider => provider.GetRequiredService<ToolTypeQueries>());

        services.AddScoped<ToolSubtypeQueries>();
        services.AddScoped<IToolSubtypeQueries>(provider => provider.GetRequiredService<ToolSubtypeQueries>());

        // PhotoSessions
        services.AddScoped<PhotoSessionsRepository>();
        services.AddScoped<IPhotoSessionsRepository>(provider => provider.GetRequiredService<PhotoSessionsRepository>());
        services.AddScoped<PhotoSessionsQueries>();
        services.AddScoped<IPhotoSessionsQueries>(provider => provider.GetRequiredService<PhotoSessionsQueries>());

        // PhotosForDetection
        services.AddScoped<PhotoForDetectionRepository>();
        services.AddScoped<IPhotoForDetectionRepository>(provider => provider.GetRequiredService<PhotoForDetectionRepository>());
        services.AddScoped<PhotoForDetectionQueries>();
        services.AddScoped<IPhotoForDetectionQueries>(provider => provider.GetRequiredService<PhotoForDetectionQueries>());

        // DetectedTools
        services.AddScoped<DetectedToolRepository>();
        services.AddScoped<IDetectedToolRepository>(provider => provider.GetRequiredService<DetectedToolRepository>());
        services.AddScoped<DetectedToolQueries>();
        services.AddScoped<IDetectedToolQueries>(provider => provider.GetRequiredService<DetectedToolQueries>());

        // ToolTransfers
        services.AddScoped<ToolTransferRepository>();
        services.AddScoped<IToolTransferRepository>(provider => provider.GetRequiredService<ToolTransferRepository>());
        services.AddScoped<ToolTransferQueries>();
        services.AddScoped<IToolTransferQueries>(provider => provider.GetRequiredService<ToolTransferQueries>());

        // ToolLiabilities
        services.AddScoped<ToolLiabilityRepository>();
        services.AddScoped<IToolLiabilityRepository>(provider => provider.GetRequiredService<ToolLiabilityRepository>());
        services.AddScoped<ToolLiabilityQueries>();
        services.AddScoped<IToolLiabilityQueries>(provider => provider.GetRequiredService<ToolLiabilityQueries>());

        // Overdue report
        services.AddScoped<OverdueReportQueries>();
        services.AddScoped<IOverdueReportQueries>(provider => provider.GetRequiredService<OverdueReportQueries>());
    }
}