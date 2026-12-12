using Cinema.Api.Models;
using FluentValidation;

namespace Cinema.Api.DTOs.Validators;

public sealed class UpdateTripRequestValidator : AbstractValidator<UpdateTripRequest>
{
    public UpdateTripRequestValidator()
    {
        RuleFor(r => r.MovieId)
            .NotEmpty();

        RuleFor(r => r.CinemaName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(Trip.CinemaNameMaxLength);

        RuleFor(r => r.Format)
            .IsInEnum();

        RuleFor(r => r.WatchedAt)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(w => w.Kind == DateTimeKind.Utc)
            .WithMessage("WatchedAt must be in UTC.");

        RuleFor(r => r.PricePaid)
            .Cascade(CascadeMode.Stop)
            .InclusiveBetween(Trip.MinPricePaid, Trip.MaxPricePaid)
            .PrecisionScale(Trip.PricePaidPrecision, Trip.PricePaidScale, ignoreTrailingZeros: true)
            .When(r => r.PricePaid is not null);

        RuleFor(r => r.Notes)
            .MaximumLength(Trip.NotesMaxLength)
            .When(r => r.Notes is not null);
    }
}
