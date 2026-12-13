using Cinema.Web.Models;
using Cinema.Web.Services;

namespace Cinema.Web.Tests.Fakes;

public sealed class FakeAuthSessionStorage : IAuthSessionStorage
{
    public AuthSession? Stored { get; set; }
    public Exception? ThrowOnGet { get; set; }
    public int GetCount { get; private set; }

    public Task<AuthSession?> Get()
    {
        GetCount++;
        if (ThrowOnGet is not null)
            throw ThrowOnGet;

        return Task.FromResult(Stored);
    }

    public Task Set(AuthSession session)
    {
        Stored = session;
        return Task.CompletedTask;
    }

    public Task Delete()
    {
        Stored = null;
        return Task.CompletedTask;
    }
}
