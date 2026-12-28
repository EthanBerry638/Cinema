namespace Cinema.Api.DTOs;

public record MovieCursor(
    string Title,
    DateOnly? ReleaseDateUk,
    Guid MovieId);
