using System.Collections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security
{
    /// <summary>
    /// Дозволяє дію лише над власним обліковим записом: ідентифікатор
    /// користувача в адресі або тілі запиту має збігатися з тим, що в токені.
    /// Адміністратор і власник можуть діяти за будь-кого у своїй компанії.
    /// </summary>
    /// <remarks>
    /// Без цієї перевірки працівник міг прочитати чужі призначення чи створити
    /// передачу від чужого імені, просто підставивши інший <c>userId</c>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class RequireSelfAttribute : Attribute, IAsyncActionFilter
    {
        /// <summary>Назва параметра маршруту з ідентифікатором користувача.</summary>
        public string? Route { get; init; }

        /// <summary>
        /// Назва властивості тіла запиту з ідентифікатором користувача.
        /// Якщо тіло містить колекцію <c>Items</c>, перевіряється кожен її елемент.
        /// </summary>
        public string? Body { get; init; }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var user = context.HttpContext.User;
            if (!user.IsPrivileged())
            {
                var me = user.GetUserId();
                if (me is null || TargetIds(context, Route, Body).Any(id => id != me))
                {
                    context.Result = Forbidden();
                    return;
                }
            }

            await next();
        }

        /// <summary>Відповідь 403 для дій над чужими даними.</summary>
        public static ObjectResult Forbidden() =>
            new(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Доступ заборонено",
                Detail = "Ця дія дозволена лише для власного облікового запису."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };

        /// <summary>Ідентифікатори з параметра маршруту <paramref name="route"/> та властивості тіла <paramref name="body"/>.</summary>
        internal static IEnumerable<Guid> TargetIds(ActionExecutingContext context, string? route, string? body)
        {
            if (route is not null &&
                context.ActionArguments.TryGetValue(route, out var routeValue) &&
                routeValue is Guid routeId)
            {
                yield return routeId;
            }

            if (body is null)
                yield break;

            foreach (var argument in context.ActionArguments.Values)
            {
                if (argument is null || argument is Guid or string or CancellationToken)
                    continue;

                if (ReadGuid(argument, body) is { } direct)
                    yield return direct;

                // Пакетні запити: { Items: [ { UserId, ... }, ... ] }
                if (argument.GetType().GetProperty("Items")?.GetValue(argument) is IEnumerable items)
                {
                    foreach (var item in items)
                    {
                        if (item is not null && ReadGuid(item, body) is { } nested)
                            yield return nested;
                    }
                }
            }
        }

        private static Guid? ReadGuid(object source, string property) =>
            source.GetType().GetProperty(property)?.GetValue(source) as Guid?;
    }
}
