using System.Text.Json.Serialization;

namespace Cinema.Api.DTOs;

public record TmdbCountryReleaseDatesResponse(
    [property: JsonPropertyName("iso_3166_1")]
    string Iso31661,
    IReadOnlyList<TmdbReleaseDateEntryResponse> ReleaseDates);
