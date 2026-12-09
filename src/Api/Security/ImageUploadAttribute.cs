using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Security;

/// <summary>
/// Для дій, що приймають фото: кожен файл форми має бути JPEG, PNG або WebP за сигнатурою
/// і не більше <see cref="ImageFiles.MaxBytes"/>. Заявлений тип виправляється на справжній.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ImageUploadAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(context.HttpContext.RequestAborted);
            foreach (var file in form.Files)
            {
                var head = new byte[12];
                int read;
                await using (var stream = file.OpenReadStream())
                    read = await stream.ReadAsync(head, context.HttpContext.RequestAborted);

                if (ImageFiles.Check(head.AsSpan(0, read), file.Length) is { } problem)
                {
                    context.Result = new BadRequestObjectResult(problem);
                    return;
                }

                if (file is FormFile concrete)
                    concrete.Headers["Content-Type"] = ImageFiles.DetectType(head.AsSpan(0, read))!;
            }
        }

        await next();
    }
}
