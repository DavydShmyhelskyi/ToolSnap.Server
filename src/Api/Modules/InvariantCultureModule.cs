using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace Api.Modules
{
    public static class InvariantCultureModule
    {
        /// <summary>
        /// Робить розбір і форматування чисел та дат незалежними від локалі ОС сервера.
        /// </summary>
        /// <remarks>
        /// Значення з <c>multipart/form-data</c> ASP.NET Core розбирає за поточною
        /// культурою потоку. На сервері з українською локаллю <c>Liters=45.5</c>
        /// відхилялось (очікувалась кома), а на англійській — навпаки. API має
        /// приймати один формат скрізь: крапка як десятковий роздільник, дати ISO 8601.
        /// </remarks>
        public static IApplicationBuilder UseInvariantCulture(this IApplicationBuilder app)
        {
            // Фонові задачі та код поза запитом (DeadlineCheckerJob, сидер).
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

            var options = new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture),
                SupportedCultures = [CultureInfo.InvariantCulture],
                SupportedUICultures = [CultureInfo.InvariantCulture]
            };
            // Культуру не можна підмінити заголовком Accept-Language, cookie чи параметром запиту.
            options.RequestCultureProviders.Clear();

            return app.UseRequestLocalization(options);
        }
    }
}
