using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using cinema.DTOs;

namespace cinema.Helpers;

public static class CursorCodec
{
    public static string EncodeTrip(TripCursor cursor)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(cursor);

        return Base64Url.EncodeToString(json);
    }

    public static bool TryDecodeTrip(string? raw, [NotNullWhen(true)] out TripCursor? cursor)
    {
        cursor = null;

        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var rawBytes = Base64Url.DecodeFromChars(raw);
        
        cursor = JsonSerializer.Deserialize<TripCursor>(rawBytes);
        
        return cursor != null;
    }
}
