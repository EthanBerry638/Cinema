namespace Cinema.Web.DTOs;

public record UserInfoResponse(
    string Email,
    bool IsEmailConfirmed);
