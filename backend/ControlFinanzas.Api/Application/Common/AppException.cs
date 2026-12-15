namespace ControlFinanzas.Api.Application.Common;

public sealed class AppException(string code, string message, int statusCode = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;

    public static AppException NotFound(string message) => new("NOT_FOUND", message, 404);
    public static AppException Conflict(string code, string message) => new(code, message, 409);
    public static AppException BadRequest(string code, string message) => new(code, message, 400);
}
