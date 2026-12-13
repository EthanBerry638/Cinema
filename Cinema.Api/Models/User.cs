using Microsoft.AspNetCore.Identity;

namespace Cinema.Api.Models;

public sealed class User : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
