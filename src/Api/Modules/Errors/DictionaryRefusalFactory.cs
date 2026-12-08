using Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class DictionaryRefusalFactory
{
    public static ObjectResult ToObjectResult(this DictionaryRefusal refusal) => refusal switch
    {
        DictionaryRefusal.SystemEntry => new("Системний запис може змінити лише розробник застосунку.")
        {
            StatusCode = StatusCodes.Status403Forbidden
        },
        DictionaryRefusal.Protected => new("Цей запис використовується системою — змінити чи видалити його не можна.")
        {
            StatusCode = StatusCodes.Status409Conflict
        },
        _ => new("Запис із такою назвою вже є.") { StatusCode = StatusCodes.Status409Conflict }
    };
}
