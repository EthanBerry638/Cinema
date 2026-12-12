namespace Cinema.Web.Models;

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    bool HasMore,
    string? NextCursor);
