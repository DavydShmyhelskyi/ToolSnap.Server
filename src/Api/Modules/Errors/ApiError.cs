using Application.Common.Localization;

namespace Api.Modules.Errors;

/// <summary>Тіло відмови: код і параметри для перекладу, український текст — запасний.</summary>
public record ApiError(string Code, IReadOnlyDictionary<string, string> Params, string Message)
{
    public static ApiError From(Exception error)
    {
        var code = ErrorCodes.Of(error);
        return new ApiError(code.Code, code.Params, error.Message);
    }
}
