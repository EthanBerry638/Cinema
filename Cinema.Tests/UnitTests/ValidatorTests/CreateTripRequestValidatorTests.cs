using Cinema.DTOs;
using Cinema.DTOs.Validators;
using Cinema.Models;

namespace Cinema.Tests.UnitTests.ValidatorTests;

public sealed class CreateTripRequestValidatorTests
{
    private readonly CreateTripRequestValidator _validator = new();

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
        var request = NewValidRequest();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldBeValid_WhenAllFieldsAreValid()
    {
        var request = new CreateTripRequest(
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
        var request = NewValidRequest() with { MovieId = Guid.Empty };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.MovieId), error.PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenCinemaNameIsEmptyOrWhitespace(string cinemaName)
    {
        var request = NewValidRequest() with { CinemaName = cinemaName };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.CinemaName), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenCinemaNameExceedsMaxLength()
    {
        var request = NewValidRequest() with
        {
            CinemaName = new string('a', Trip.CinemaNameMaxLength + 1)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.CinemaName), error.PropertyName);
    }

    [Theory]
    [InlineData((Format)(-1))]
    [InlineData((Format)999)]
    public void Validate_ShouldFail_WhenFormatIsInvalid(Format format)
    {
        var request = NewValidRequest() with { Format = format };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.Format), error.PropertyName);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void Validate_ShouldFail_WhenWatchedAtIsNotUtc(DateTimeKind kind)
    {
        var request = NewValidRequest() with
        {
            WatchedAt = new DateTime(2026, 12, 12, 19, 30, 0, kind)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.WatchedAt), error.PropertyName);
    }

    [Theory]
    [MemberData(nameof(ValidPrices))]
    public void Validate_ShouldBeValid_WhenPricePaidIsValid(decimal pricePaid)
    {
        var request = NewValidRequest() with { PricePaid = pricePaid };

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Validate_ShouldFail_WhenPricePaidIsInvalid(decimal pricePaid)
    {
        var request = NewValidRequest() with { PricePaid = pricePaid };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.PricePaid), error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldFail_WhenNotesExceedsMaxLength()
    {
        var request = NewValidRequest() with
        {
            Notes = new string('n', Trip.NotesMaxLength + 1)
        };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateTripRequest.Notes), error.PropertyName);
    }

    private static CreateTripRequest NewValidRequest() =>
        new(
            MovieId: Guid.NewGuid(),
            CinemaName: "Odeon Leicester Square",
            Format: Format.Standard);
}
