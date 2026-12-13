namespace Cinema.Web.DTOs;

public record AuthTokenResponse(
    string TokenType,
    string AccessToken,
    long ExpiresIn,
    string RefreshToken);
