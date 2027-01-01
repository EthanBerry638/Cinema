using System.Diagnostics.CodeAnalysis;

namespace Cinema.Api.DTOs;

public record TmdbResult<T>(
    TmdbStatus Status,
    T? Data,
    TimeSpan? RetryAfter)
{
    [MemberNotNullWhen(true, nameof(Data))]
    public bool IsSuccess => Status == TmdbStatus.Success;

    public static TmdbResult<T> Ok(T data) => new(TmdbStatus.Success, data, null);
    public static TmdbResult<T> Fail(TmdbStatus status, TimeSpan? retryAfter = null) => new(status, default, retryAfter);
}
