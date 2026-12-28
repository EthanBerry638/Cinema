namespace Cinema.Api.Helpers;

public static class PosterUrlBuilder
{
    public static string? Build(string posterBaseUrl, string? posterPath)
    {
        if (string.IsNullOrWhiteSpace(posterPath)) return null;

        var trimmedPath = posterPath.Trim().TrimStart('/');
        return trimmedPath.Length == 0
            ? null
            : $"{posterBaseUrl.TrimEnd('/')}/{trimmedPath}";
    }
}
