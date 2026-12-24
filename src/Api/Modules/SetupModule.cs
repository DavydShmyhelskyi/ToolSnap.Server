using Api.Filters;
using Api.Services.Abstract;
using Api.Services.Implementation;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Application.Services;
using FluentValidation;

namespace Api.Modules
{
    public static class SetupModule
    {
        public static void SetupServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddControllers(options =>
            {
                options.Filters.Add<ValidationFilter>();
                options.Filters.Add<ApiErrorFilter>();
                options.Filters.Add<ValidationExceptionFilter>();
                options.Filters.Add<InUseExceptionFilter>();
                options.Filters.Add<InvalidValueExceptionFilter>();
                options.Filters.Add<Api.Security.TemporaryPasswordFilter>();
                options.Filters.Add<Api.Security.ShowcaseFilter>();
                options.Filters.Add<Api.Security.SubscriptionFilter>();
                // Розробник застосунку — лише системні налаштування й спільні довідники.
                options.Filters.Add<Api.Security.AppDeveloperScopeFilter>();
                options.Filters.Add<Api.Security.DeveloperAccess.Audit>();
                options.Filters.Add<Api.Security.ModuleFilter>();
                // Порції списків панелі: пошук, фільтри й сортування на сервері.
                options.Filters.Add<Api.Modules.ListChunkFilter>();
            });
            services.AddCors();
            services.AddMemoryCache();
            services.AddRequestValidators();
            services.AddApplicationSettings(configuration);
            services.AddControllerServices();
        }


        public static void AddCors(this IServiceCollection services)
        {
            services.AddCors(options =>
                options.AddDefaultPolicy(policy =>
                    policy.SetIsOriginAllowed(_ => true)
                           .AllowAnyHeader()
                           .AllowAnyMethod()
                           .AllowCredentials()));
        }


        private static void AddRequestValidators(this IServiceCollection services)
        {
            services.AddValidatorsFromAssemblyContaining<Program>();
        }


        private static void AddApplicationSettings(this IServiceCollection services, IConfiguration configuration)
        {
            var settings = configuration.Get<ApplicationSettings>();
            if (settings != null)
            {
                services.AddSingleton(settings);
            }

            var geminiSettings = configuration.GetSection(GeminiSettings.SectionName).Get<GeminiSettings>()
                                 ?? new GeminiSettings();
            services.AddSingleton(geminiSettings);

            services.AddSingleton(configuration.GetSection(SessionSettings.SectionName).Get<SessionSettings>()
                                  ?? new SessionSettings());
        }



        private static void AddControllerServices(this IServiceCollection services)
        {
            services.AddScoped<Application.Common.Interfaces.ICurrentUser, Services.CurrentUserAccessor>();
            services.AddScoped<Services.CurrentTenant>();
            services.AddScoped<Application.Common.Interfaces.ICurrentTenant>(
                sp => sp.GetRequiredService<Services.CurrentTenant>());
            services.AddScoped<Application.Common.Interfaces.ITenantControl>(
                sp => sp.GetRequiredService<Services.CurrentTenant>());
            services.AddScoped<IActionTypeControllerService, ActionTypeControllerService>();
            services.AddScoped<IBrandControllerService, BrandControllerService>();
            services.AddScoped<IDetectedToolControllerService, DetectedToolControllerService>();
            services.AddScoped<ILocationControllerService, LocationControllerService>();
            services.AddScoped<ILocationTypeControllerService, LocationTypeControllerService>();
            services.AddScoped<IModelControllerService, ModelControllerService>();
            services.AddScoped<IPhotoForDetectionControllerService, PhotoForDetectionControllerService>();
            services.AddScoped<IPhotoSessionControllerService, PhotoSessionControllerService>();
            services.AddScoped<IPhotoTypeControllerService, PhotoTypeControllerService>();
            services.AddScoped<IRoleControllerService, RoleControllerService>();
            services.AddScoped<IToolAssignmentControllerService, ToolAssignmentControllerService>();
            services.AddScoped<IToolControllerService, ToolControllerService>();
            services.AddScoped<IToolPhotoControllerService, ToolPhotoControllerService>();
            services.AddScoped<IToolStatusControllerService, ToolStatusControllerService>();
            services.AddScoped<IToolTypeControllerService, ToolTypeControllerService>();
            services.AddScoped<IUserControllerService, UserControllerService>();
            services.AddScoped<SessionIssuer>();
            services.AddScoped<Services.SyncSnapshotBuilder>();
            services.AddScoped<IToolWithAssignmentService, ToolWithAssignmentService>();
            services.AddScoped<Application.Common.Interfaces.Services.IModelResolver,
                Application.Common.Interfaces.Services.ModelResolver>();
            services.AddScoped<Application.Common.Interfaces.Services.IVehicleModelResolver,
                Application.Common.Interfaces.Services.VehicleModelResolver>();
            services.AddScoped<IToolTransferControllerService, ToolTransferControllerService>();
            services.AddScoped<Services.DetectionQueueService>();
        }
    }
}
