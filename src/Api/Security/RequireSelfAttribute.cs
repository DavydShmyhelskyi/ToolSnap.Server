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
                if (me is null || TargetUserIds(context).Any(id => id != me))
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

        private IEnumerable<Guid> TargetUserIds(ActionExecutingContext context)
        {
            if (Route is not null &&
                context.ActionArguments.TryGetValue(Route, out var routeValue) &&
                routeValue is Guid routeId)
            {
                yield return routeId;
            }

            if (Body is null)
                yield break;

            foreach (var argument in context.ActionArguments.Values)
            {
                if (argument is null || argument is Guid or string or CancellationToken)
                    continue;

                if (ReadGuid(argument, Body) is { } direct)
                    yield return direct;

                // Пакетні запити: { Items: [ { UserId, ... }, ... ] }
                if (argument.GetType().GetProperty("Items")?.GetValue(argument) is IEnumerable items)
                {
                    foreach (var item in items)
                    {
                        if (item is not null && ReadGuid(item, Body) is { } nested)
                            yield return nested;
                    }
                }
            }
        }

        private static Guid? ReadGuid(object source, string property) =>
            source.GetType().GetProperty(property)?.GetValue(source) as Guid?;
    }
}
