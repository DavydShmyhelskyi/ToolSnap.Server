using Application.Common.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Filters;

/// <summary>
/// Видалення запису, на який ще посилаються інші, база відхиляє зовнішнім
/// ключем. Це не збій сервера, а конфлікт, який людина може зрозуміти.
/// </summary>
public class InUseExceptionFilter : IExceptionFilter
{
    public const string Message = "Запис використовується в інших даних, тому видалити його не можна.";

    public void OnException(ExceptionContext context)
    {
        if (HttpMethods.IsDelete(context.HttpContext.Request.Method)
            && ForeignKeyViolation.Is(context.Exception))
        {
            context.Result = new ConflictObjectResult(Message);
            context.ExceptionHandled = true;
        }
    }
}
