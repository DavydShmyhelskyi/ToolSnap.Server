using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Services;
using Application.Entities.PhotoSessions.Exceptions;
using Domain.Models.PhotoSessions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>
/// Працівник працює лише зі своїми фотосесіями; чужа для нього «не існує».
/// Адміністратор і власник можуть діяти з будь-якою у своїй компанії.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireOwnPhotoSessionAttribute : Attribute, IAsyncActionFilter
{
    private const string BodyProperty = "PhotoSessionId";

    /// <summary>Назва параметра маршруту; без неї береться <c>PhotoSessionId</c> з тіла чи його <c>Items</c>.</summary>
    public string? Route { get; init; }

    /// <summary>
    /// Дозволити й фото репортів про пошкодження, які працівник бачить у себе в телефоні:
    /// невирішені показують кожному, хто бере інструмент чи техніку.
    /// </summary>
    public bool AllowDamageReports { get; init; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (!user.IsPrivileged())
        {
            var ids = RequireSelfAttribute.TargetIds(context, Route, Route is null ? BodyProperty : null)
                .Distinct().ToList();
            var cancellationToken = context.HttpContext.RequestAborted;
            var sessions = await context.HttpContext.RequestServices.GetRequiredService<IPhotoSessionsQueries>()
                .GetByIdsAsync(ids, cancellationToken);

            // Неіснуючу сесію відхилить сама дія.
            var foreign = sessions.Where(s => s.UserId is null || s.UserId != user.GetUserId())
                .Select(s => s.Id.Value).ToList();
            if (foreign.Count > 0 && AllowDamageReports && user.GetUserId() is { } me)
            {
                var reports = context.HttpContext.RequestServices.GetRequiredService<IDamageReports>();
                var visible = (await reports.OpenAsync(cancellationToken))
                    .Concat(await reports.ListAsync(me, false, cancellationToken))
                    .Select(r => r.PhotoSessionId).ToHashSet();
                foreign.RemoveAll(id => visible.Contains(id));
            }

            if (foreign.Count > 0)
            {
                context.Result = new PhotoSessionNotFoundException(new PhotoSessionId(foreign[0])).ToObjectResult();
                return;
            }
        }

        await next();
    }
}
