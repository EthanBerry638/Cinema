namespace cinema.DTOs;

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    bool HasMore,
    string? NextCursor);