namespace Cinema.Api.DTOs;

public record TmdbReleaseDatesResponse(
    IReadOnlyList<TmdbCountryReleaseDatesResponse> Results);
