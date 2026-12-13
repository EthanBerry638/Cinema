using Cinema.Web.Models;

namespace Cinema.Web.Services;

public sealed class TokenStore(IAuthSessionStorage storage)
{
    private readonly IAuthSessionStorage _storage = storage;

    public AuthSession? Current { get; private set; }
    public bool IsInitialized { get; private set; }

    public event Action? OnChange;

    public async Task Initialize()
    {
        if (IsInitialized)
            return;

        try
        {
            Current = await _storage.Get();
            IsInitialized = true;
            OnChange?.Invoke();
        }
        catch (InvalidOperationException)
        {
            // JS interop is unavailable during static prerendering; retry after interactive render.
        }
    }

    public async Task Set(AuthSession session)
    {
        Current = session;
        IsInitialized = true;
        await _storage.Set(session);
        OnChange?.Invoke();
    }

    public async Task Clear()
    {
        Current = null;
        IsInitialized = true;
        await _storage.Delete();
        OnChange?.Invoke();
    }
}
