using Cinema.Api.DTOs;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Helpers;

namespace Cinema.Api.Tests.UnitTests.ValidatorTests;

public sealed class MyTripsRequestValidatorTests
{
    private readonly MyTripsRequestValidator _validator = new();

    [Fact]
    public void Validate_ShouldBeValid_WhenUsingDefaults()
    {
        var request = new MyTripsRequest();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(MyTripsRequestValidator.MinLimit)]
    [InlineData(20)]
    [InlineData(MyTripsRequestValidator.MaxLimit)]
    public void Validate_ShouldBeValid_WhenLimitIsWithinBounds(int limit)
    {
        var request = new MyTripsRequest(Limit: limit);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(MyTripsRequestValidator.MaxLimit + 1)]
    public void Validate_ShouldFail_WhenLimitIsOutOfBounds(int limit)
    {
        var request = new MyTripsRequest(Limit: limit);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MyTripsRequest.Limit), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenCursorIsValid()
    {
        var cursor = CursorCodec.EncodeTrip(new TripCursor(
            WatchedAt: new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc),
            CreatedAt: new DateTime(2026, 11, 2, 10, 15, 30, DateTimeKind.Utc),
            TripId: Guid.NewGuid()));
        var request = new MyTripsRequest(Cursor: cursor);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("not-a-valid-cursor")]
    public void Validate_ShouldFail_WhenCursorIsInvalid(string cursor)
    {
        var request = new MyTripsRequest(Cursor: cursor);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(MyTripsRequest.Cursor), error.PropertyName);
    }
}
