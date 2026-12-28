using Cinema.Api.DTOs;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Helpers;

namespace Cinema.Api.Tests.UnitTests.ValidatorTests;

public sealed class MoviesRequestValidatorTests
{
    private readonly MoviesRequestValidator _validator = new();

    [Fact]
    public void Validate_ShouldBeValid_WhenUsingDefaults()
    {
        var request = new MoviesRequest();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(MoviesRequestValidator.MinLimit)]
    [InlineData(20)]
    [InlineData(MoviesRequestValidator.MaxLimit)]
    public void Validate_ShouldBeValid_WhenLimitIsWithinBounds(int limit)
    {
        var request = new MoviesRequest(Limit: limit);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(MoviesRequestValidator.MaxLimit + 1)]
    public void Validate_ShouldFail_WhenLimitIsOutOfBounds(int limit)
    {
        var request = new MoviesRequest(Limit: limit);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MoviesRequest.Limit), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenCursorIsValid()
    {
        var cursor = CursorCodec.EncodeMovie(new MovieCursor(
            Title: "Dune: Part Two",
            ReleaseDateUk: new DateOnly(2024, 3, 1),
            MovieId: Guid.NewGuid()));
        var request = new MoviesRequest(Cursor: cursor);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenCursorHasNullReleaseDateUk()
    {
        var cursor = CursorCodec.EncodeMovie(new MovieCursor(
            Title: "Untitled Sci-Fi",
            ReleaseDateUk: null,
            MovieId: Guid.NewGuid()));
        var request = new MoviesRequest(Cursor: cursor);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("not-a-valid-cursor")]
    public void Validate_ShouldFail_WhenCursorIsInvalid(string cursor)
    {
        var request = new MoviesRequest(Cursor: cursor);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MoviesRequest.Cursor), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenCursorIsTripCursor()
    {
        var tripCursor = CursorCodec.EncodeTrip(new TripCursor(
            WatchedAt: new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc),
            CreatedAt: new DateTime(2026, 11, 2, 10, 15, 30, DateTimeKind.Utc),
            TripId: Guid.NewGuid()));
        var request = new MoviesRequest(Cursor: tripCursor);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MoviesRequest.Cursor), error.PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Dune")]
    public void Validate_ShouldBeValid_WhenSearchIsWithinMaxLength(string search)
    {
        var request = new MoviesRequest(Search: search);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenSearchIsAtMaxLength()
    {
        var request = new MoviesRequest(Search: new string('a', MoviesRequestValidator.MaxSearchLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenSearchExceedsMaxLength()
    {
        var request = new MoviesRequest(Search: new string('a', MoviesRequestValidator.MaxSearchLength + 1));

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MoviesRequest.Search), error.PropertyName);
    }
}
