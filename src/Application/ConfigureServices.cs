using Application.Common.Behaviours;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Application
{
    public static class ConfigureServices
    {
        public static void AddApplicationServices(this IServiceCollection services)
        {
            services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
            services.AddMediatR(configuration => configuration.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
            services.AddScoped<Entities.Sync.SyncActionExecutor>();

            // Типи даних, які можна імпортувати з Excel (порядок = порядок вкладок у панелі).
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.ToolsImport>();
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.LocationsImport>();
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.WorkersImport>();
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.BrandsImport>();
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.ToolTypesImport>();
            services.AddScoped<Entities.Imports.IImportType, Entities.Imports.ModelsImport>();
        }
    }
}
