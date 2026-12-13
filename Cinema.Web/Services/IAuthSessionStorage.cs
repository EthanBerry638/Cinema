using Cinema.Web.Models;

namespace Cinema.Web.Services;

public interface IAuthSessionStorage
{
    Task<AuthSession?> Get();
    Task Set(AuthSession session);
    Task Delete();
}
