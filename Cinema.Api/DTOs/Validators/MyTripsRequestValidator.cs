using Cinema.Api.Helpers;
using FluentValidation;

namespace Cinema.Api.DTOs.Validators;

public sealed class MyTripsRequestValidator : AbstractValidator<MyTripsRequest>
{
    public const int MinLimit = 1;
    public const int MaxLimit = 100;

    public MyTripsRequestValidator()
    {
        RuleFor(r => r.Limit)
            .InclusiveBetween(MinLimit, MaxLimit);

        RuleFor(r => r.Cursor)
            .Must(c => CursorCodec.TryDecodeTrip(c, out _))
            .WithMessage("Cursor is invalid.")
            .When(r => r.Cursor is not null);
    }
}
