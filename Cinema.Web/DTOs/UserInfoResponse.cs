namespace Cinema.Web.Models;

public record UserInfoResponse(
    string Email,
    bool IsEmailConfirmed);
