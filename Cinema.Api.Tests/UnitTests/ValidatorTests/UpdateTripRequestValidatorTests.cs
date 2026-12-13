using Cinema.Api.DTOs;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Models;

namespace Cinema.Api.Tests.UnitTests.ValidatorTests;

public sealed class UpdateTripRequestValidatorTests
{
    private readonly UpdateTripRequestValidator _validator = new();

    public static TheoryData<decimal> ValidPrices =>
    [
        Trip.MinPricePaid,
        14.5M,
        14.50M,
        14.500M,
        Trip.MaxPricePaid
    ];

    public static TheoryData<decimal> InvalidPrices =>
    [
        -0.01M,
        -100M,
        Trip.MaxPricePaid + 0.01M,
        12.345M
    ];

    [Fact]
    public void Validate_ShouldBeValid_WhenOnlyRequiredFieldsAreProvided()
    {
        var request = TestData.NewUpdateTripRequest();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenAllFieldsAreValid()
    {
        var request = new UpdateTripRequest(
            MovieId: Guid.NewGuid(),
            CinemaName: new string('a', Trip.CinemaNameMaxLength),
            Format: Format.Dolby,
            WatchedAt: new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc),
            PricePaid: 18.50M,
            Notes: new string('n', Trip.NotesMaxLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenMovieIdIsEmpty()
    {
        var request = TestData.NewUpdateTripRequest() with { MovieId = Guid.Empty };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.MovieId), error.PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenCinemaNameIsEmptyOrWhitespace(string cinemaName)
    {
        var request = TestData.NewUpdateTripRequest() with { CinemaName = cinemaName };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.CinemaName), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenCinemaNameExceedsMaxLength()
    {
        var request = TestData.NewUpdateTripRequest() with
        {
            CinemaName = new string('a', Trip.CinemaNameMaxLength + 1)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.CinemaName), error.PropertyName);
    }

    [Theory]
    [InlineData((Format)(-1))]
    [InlineData((Format)999)]
    public void Validate_ShouldFail_WhenFormatIsInvalid(Format format)
    {
        var request = TestData.NewUpdateTripRequest() with { Format = format };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.Format), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenWatchedAtIsEmpty()
    {
        var request = TestData.NewUpdateTripRequest() with { WatchedAt = default };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.WatchedAt), error.PropertyName);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void Validate_ShouldFail_WhenWatchedAtIsNotUtc(DateTimeKind kind)
    {
        var request = TestData.NewUpdateTripRequest() with
        {
            WatchedAt = new DateTime(2026, 12, 12, 19, 30, 0, kind)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.WatchedAt), error.PropertyName);
    }

    [Theory]
    [MemberData(nameof(ValidPrices))]
    public void Validate_ShouldBeValid_WhenPricePaidIsValid(decimal pricePaid)
    {
        var request = TestData.NewUpdateTripRequest() with { PricePaid = pricePaid };

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Validate_ShouldFail_WhenPricePaidIsInvalid(decimal pricePaid)
    {
        var request = TestData.NewUpdateTripRequest() with { PricePaid = pricePaid };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.PricePaid), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenNotesExceedsMaxLength()
    {
        var request = TestData.NewUpdateTripRequest() with
        {
            Notes = new string('n', Trip.NotesMaxLength + 1)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateTripRequest.Notes), error.PropertyName);
    }
}
