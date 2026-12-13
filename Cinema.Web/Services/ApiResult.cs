using System.Net;

namespace Cinema.Web.Services;

public sealed record ApiResult(
    bool IsSuccess,
    HttpStatusCode? StatusCode = null,
    string? ErrorMessage = null,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static ApiResult Ok() => new(true);

    public static ApiResult Fail(
        string errorMessage,
        HttpStatusCode? statusCode = null,
        IReadOnlyDictionary<string, string[]>? validationErrors = null) =>
        new(false, statusCode, errorMessage, validationErrors);
}

public sealed record ApiResult<T>(
    bool IsSuccess,
    T? Data = default,
    HttpStatusCode? StatusCode = null,
    string? ErrorMessage = null,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static ApiResult<T> Ok(T data) => new(true, data);

    public static ApiResult<T> Fail(
        string errorMessage,
        HttpStatusCode? statusCode = null,
        IReadOnlyDictionary<string, string[]>? validationErrors = null) =>
        new(false, default, statusCode, errorMessage, validationErrors);
}
