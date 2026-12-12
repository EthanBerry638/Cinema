namespace Cinema.Web.Models;

public record AuthTokenResponse(
    string TokenType,
    string AccessToken,
    long ExpiresIn,
    string RefreshToken);
