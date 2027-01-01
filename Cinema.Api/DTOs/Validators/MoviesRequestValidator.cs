using Cinema.Api.Helpers;
using FluentValidation;

namespace Cinema.Api.DTOs.Validators;

public sealed class MoviesRequestValidator : AbstractValidator<MoviesRequest>
{
    public const int MinLimit = 1;
    public const int MaxLimit = 100;
    public const int MaxSearchLength = 300;

    public MoviesRequestValidator()
    {
        RuleFor(r => r.Limit)
            .InclusiveBetween(MinLimit, MaxLimit);

        RuleFor(r => r.Cursor)
            .Must(c => CursorCodec.TryDecodeMovie(c, out _))
            .WithMessage("Cursor is invalid.")
            .When(r => r.Cursor is not null);

        RuleFor(r => r.Search)
            .MaximumLength(MaxSearchLength)
            .When(r => r.Search is not null);
    }
}
