using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace Cinema.Web.Services;

internal static class ApiResponseReader
{
    public const string NetworkErrorMessage = "Unable to reach the server. Please try again.";

    private const string UnexpectedResponseMessage = "Received an unexpected response from the server.";
    private const string ValidationErrorMessage = "Please check your input and try again.";
    private const string UnauthorizedErrorMessage = "You are not authorized. Please sign in again.";
    private const string NotFoundErrorMessage = "The requested resource was not found.";
    private const string RateLimitErrorMessage = "Too many requests. Please wait a moment and try again.";
    private const string ServerErrorMessage = "Something went wrong. Please try again.";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<ApiResult> Read(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return ApiResult.Ok();

        var (errorMessage, validationErrors) = await ReadError(response, ct);
        return ApiResult.Fail(errorMessage, response.StatusCode, validationErrors);
    }

    public static async Task<ApiResult<T>> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            var (errorMessage, validationErrors) = await ReadError(response, ct);
            return ApiResult<T>.Fail(errorMessage, response.StatusCode, validationErrors);
        }

        try
        {
            var data = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
            return data is not null
                ? ApiResult<T>.Ok(data)
                : ApiResult<T>.Fail(UnexpectedResponseMessage, response.StatusCode);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return ApiResult<T>.Fail(UnexpectedResponseMessage, response.StatusCode);
        }
    }

    private static async Task<(string ErrorMessage, IReadOnlyDictionary<string, string[]>? ValidationErrors)> ReadError(
        HttpResponseMessage response,
        CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problem = await TryReadJson<ValidationProblemDetails>(response, ct);
            var validationErrors = problem?.Errors is { Count: > 0 }
                ? problem.Errors.ToDictionary(e => e.Key, e => e.Value)
                : null;
            var message = !string.IsNullOrWhiteSpace(problem?.Title)
                ? problem.Title
                : ValidationErrorMessage;

            return (message, validationErrors);
        }

        var fallbackMessage = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => UnauthorizedErrorMessage,
            HttpStatusCode.NotFound => NotFoundErrorMessage,
            HttpStatusCode.TooManyRequests => RateLimitErrorMessage,
            _ => await ReadProblemTitleOrDefault(response, ct)
        };

        return (fallbackMessage, null);
    }

    private static async Task<string> ReadProblemTitleOrDefault(HttpResponseMessage response, CancellationToken ct)
    {
        var problem = await TryReadJson<ProblemDetails>(response, ct);
        return !string.IsNullOrWhiteSpace(problem?.Title)
            ? problem.Title
            : ServerErrorMessage;
    }

    private static async Task<T?> TryReadJson<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return default;
        }
    }
}
