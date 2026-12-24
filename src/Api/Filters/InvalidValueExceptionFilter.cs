using Application.Common.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Filters;

/// <summary>
/// Число, яке не вміщається в стовпець, чи символ, якого база не зберігає, — помилка запиту, а не сервера.
/// Дії телефона відповідають так само (<c>ApplySyncActionCommand</c>).
/// </summary>
public class InvalidValueExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (!InvalidValueViolation.Is(context.Exception)) return;
        context.Result = new BadRequestObjectResult(InvalidValueViolation.Message);
        context.ExceptionHandled = true;
    }
}
