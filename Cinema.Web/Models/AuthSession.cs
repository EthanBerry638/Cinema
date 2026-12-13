namespace Cinema.Web.Models;

public record AuthSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAtUtc,
    string Email);
