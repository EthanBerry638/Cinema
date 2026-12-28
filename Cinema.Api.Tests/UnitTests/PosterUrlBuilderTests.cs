using Cinema.Api.Helpers;

namespace Cinema.Api.Tests.UnitTests;

public sealed class PosterUrlBuilderTests
{
    private const string PosterBaseUrl = "https://image.tmdb.org/t/p/w500";

    [Fact]
    public void Build_ShouldReturnFullUrl_WhenPosterPathHasLeadingSlash()
    {
        var result = PosterUrlBuilder.Build(PosterBaseUrl, "/1E5baAaEse26fej7uHcjOgEE2t2.jpg");

        Assert.Equal("https://image.tmdb.org/t/p/w500/1E5baAaEse26fej7uHcjOgEE2t2.jpg", result);
    }

    [Fact]
    public void Build_ShouldReturnFullUrl_WhenPosterPathHasNoLeadingSlash()
    {
        var result = PosterUrlBuilder.Build(PosterBaseUrl, "1E5baAaEse26fej7uHcjOgEE2t2.jpg");

        Assert.Equal("https://image.tmdb.org/t/p/w500/1E5baAaEse26fej7uHcjOgEE2t2.jpg", result);
    }

    [Theory]
    [InlineData("https://image.tmdb.org/t/p/w500/", "/poster.jpg")]
    [InlineData("https://image.tmdb.org/t/p/w500///", "///poster.jpg")]
    [InlineData("https://image.tmdb.org/t/p/w500", "///poster.jpg")]
    public void Build_ShouldNormalizeSlashes_WhenBaseUrlOrPathHasExtraSlashes(
        string baseUrl,
        string posterPath)
    {
        var result = PosterUrlBuilder.Build(baseUrl, posterPath);

        Assert.Equal("https://image.tmdb.org/t/p/w500/poster.jpg", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Build_ShouldReturnNull_WhenPosterPathIsNullOrWhitespace(string? posterPath)
    {
        var result = PosterUrlBuilder.Build(PosterBaseUrl, posterPath);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("///")]
    [InlineData(" / ")]
    public void Build_ShouldReturnNull_WhenPosterPathContainsOnlySlashes(string posterPath)
    {
        var result = PosterUrlBuilder.Build(PosterBaseUrl, posterPath);

        Assert.Null(result);
    }
}
