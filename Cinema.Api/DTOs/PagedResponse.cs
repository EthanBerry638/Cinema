namespace Cinema.Api.DTOs;

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    bool HasMore,
    string? NextCursor);
