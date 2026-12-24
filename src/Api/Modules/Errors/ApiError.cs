using Application.Common.Localization;
using Application.Common.Persistence;

namespace Api.Modules.Errors;

/// <summary>Тіло відмови: код і параметри для перекладу, текст сервера — запасний.</summary>
public record ApiError(string Code, IReadOnlyDictionary<string, string> Params, string Message)
{
    public static ApiError From(Exception error)
    {
        // Обробник загорнув відмову бази в «неочікувану»: статус виправить ApiErrorFilter.
        if (InvalidValueViolation.Is(error)) return From(InvalidValueViolation.Message, StatusCodes.Status400BadRequest);
        var code = ErrorCodes.Of(error);
        return new ApiError(code.Code, code.Params, error.Message);
    }

    public static ApiError From(string message, int status)
    {
        var code = ErrorCodes.OfMessage(message);
        return new ApiError(code?.Code ?? FallbackCode(status),
            code?.Params ?? new Dictionary<string, string>(), message);
    }

    /// <summary>Код для відмови, тексту якої немає в каталозі.</summary>
    public static string FallbackCode(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "invalid_data",
        StatusCodes.Status401Unauthorized => "session_ended",
        StatusCodes.Status403Forbidden => "access_denied",
        StatusCodes.Status404NotFound => "record_not_found",
        _ => ErrorCodes.Unexpected
    };
}
