namespace Cinema.Web.DTOs;

public record LoginRequest(
    string Email,
    string Password);
