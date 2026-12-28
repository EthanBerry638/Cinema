using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Cinema.Api.DTOs;

namespace Cinema.Api.Helpers;

public static class CursorCodec
{
    public static string EncodeTrip(TripCursor cursor)
    {
        return Encode(cursor);
    }

    public static bool TryDecodeTrip(string? raw, [NotNullWhen(true)] out TripCursor? cursor)
    {
        cursor = null;

        if (!TryDecode<TripCursor>(raw, out var decoded)) return false;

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
        return Encode(cursor);
    }

    public static bool TryDecodeMovie(string? raw, [NotNullWhen(true)] out MovieCursor? cursor)
    {
        cursor = null;

        if (!TryDecode<MovieCursor>(raw, out var decoded)) return false;

        if (decoded.MovieId == Guid.Empty ||
            string.IsNullOrWhiteSpace(decoded.Title))
        {
            return false;
        }

        cursor = decoded;
        return true;
    }

    private static string Encode<T>(T cursor)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(cursor);
        return Base64Url.EncodeToString(json);
    }

    private static bool TryDecode<T>(string? raw, [NotNullWhen(true)] out T? decoded)
        where T : class
    {
        decoded = null;

        if (string.IsNullOrWhiteSpace(raw)) return false;

        try
        {
            var rawBytes = Base64Url.DecodeFromChars(raw);
            decoded = JsonSerializer.Deserialize<T>(rawBytes);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return false;
        }

        return decoded is not null;
    }
}
