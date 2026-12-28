using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Cinema.Api.DTOs;
using Cinema.Api.Models;

namespace Cinema.Api.Helpers;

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

        if (string.IsNullOrWhiteSpace(raw)) return false;

        TripCursor? decoded;

        try
        {
            var rawBytes = Base64Url.DecodeFromChars(raw);
            decoded = JsonSerializer.Deserialize<TripCursor>(rawBytes);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return false;
        }

        if (decoded is null) return false;

        if (decoded.TripId == Guid.Empty ||
            decoded.CreatedAt.Kind is not DateTimeKind.Utc ||
            decoded.WatchedAt.Kind is not DateTimeKind.Utc)
        {
            return false;
        }

        cursor = decoded;
        return true;
    }

    public static string EncodeMovie(MovieCursor cursor)
    {
        throw new NotImplementedException();
    }

    public static bool TryDecodeMovie(string? raw, [NotNullWhen(true)] out MovieCursor? cursor)
    {
        throw new NotImplementedException();
    }
}
