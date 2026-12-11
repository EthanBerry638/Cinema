using System.Buffers.Text;
using System.Text;
using cinema.DTOs;
using cinema.Helpers;

namespace cinema.tests.Unit_Tests;

public class CursorCodecTests
{
    [Fact]
    public void EncodeTripAndTryDecodeTrip_ShouldRoundTripCursor_WhenCursorIsValid()
    {
        var cursor = new TripCursor(
            WatchedAt: new DateTime(2026, 11, 1, 19, 30, 0, 123, 456, DateTimeKind.Utc),
            CreatedAt: new DateTime(2026, 11, 2, 10, 15, 30, 789, 123, DateTimeKind.Utc),
            TripId: Guid.NewGuid());

        var encoded = CursorCodec.EncodeTrip(cursor);
        var success = CursorCodec.TryDecodeTrip(encoded, out var decoded);

        Assert.True(success);
        Assert.NotNull(decoded);
        Assert.Equal(cursor, decoded);
        Assert.Equal(DateTimeKind.Utc, decoded.WatchedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, decoded.CreatedAt.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void TryDecodeTrip_ReturnsFalse_WhenCursorIsNotValid(string? raw)
    {
        var success = CursorCodec.TryDecodeTrip(raw, out var decoded);
        
        Assert.False(success);
        Assert.Null(decoded);
    }
    
    [Theory]
    [InlineData("not!valid@base64")] 
    [InlineData("abc+def/")]         
    [InlineData("YWJj=")]            
    [InlineData("a")]              
    [InlineData("ab cd")]       
    public void TryDecodeTrip_ShouldReturnFalse_WhenRawIsInvalidBase64Url(string raw)
    {
        var success = CursorCodec.TryDecodeTrip(raw, out var decoded);

        Assert.False(success);
        Assert.Null(decoded);
    }
    
    [Theory]
    [InlineData("not json")]
    [InlineData("{bad json")]
    [InlineData("[]")]
    public void TryDecodeTrip_ShouldReturnFalse_WhenPayloadIsInvalidJson(string json)
    {
        var raw = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        var success = CursorCodec.TryDecodeTrip(raw, out var decoded);

        Assert.False(success);
        Assert.Null(decoded);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"WatchedAt":"2026-11-01T19:30:00Z","CreatedAt":"2026-11-02T10:15:30Z"}""")]
    [InlineData("""{"CreatedAt":"2026-11-02T10:15:30Z","TripId":"11111111-1111-1111-1111-111111111111"}""")]
    [InlineData("""{"WatchedAt":"2026-11-01T19:30:00Z","TripId":"11111111-1111-1111-1111-111111111111"}""")]
    public void TryDecodeTrip_ShouldReturnFalse_WhenRequiredFieldsAreMissingOrDefault(string json)
    {
        var raw = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        var success = CursorCodec.TryDecodeTrip(raw, out var decoded);

        Assert.False(success);
        Assert.Null(decoded);
    }

    [Theory]
    [InlineData("""{"WatchedAt":"2026-11-01T19:30:00","CreatedAt":"2026-11-02T10:15:30Z","TripId":"11111111-1111-1111-1111-111111111111"}""")]
    [InlineData("""{"WatchedAt":"2026-11-01T19:30:00Z","CreatedAt":"2026-11-02T10:15:30","TripId":"11111111-1111-1111-1111-111111111111"}""")]
    [InlineData("""{"WatchedAt":"2026-11-01T19:30:00+02:00","CreatedAt":"2026-11-02T10:15:30Z","TripId":"11111111-1111-1111-1111-111111111111"}""")]
    public void TryDecodeTrip_ShouldReturnFalse_WhenTimestampsAreNotUtc(string json)
    {
        var raw = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        var success = CursorCodec.TryDecodeTrip(raw, out var decoded);

        Assert.False(success);
        Assert.Null(decoded);
    }
}
