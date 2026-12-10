using System.Diagnostics.CodeAnalysis;
using cinema.DTOs;

namespace cinema.Helpers;

public static class CursorCodec
{
    public static string EncodeTrip(TripCursor cursor)
    {
        throw new NotImplementedException();
    }

    public static bool TryDecodeTrip(string? raw, [NotNullWhen(true)] out TripCursor? cursor)
    {
        throw new NotImplementedException();
    }
}
