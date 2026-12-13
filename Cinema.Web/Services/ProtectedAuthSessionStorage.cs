using System.Security.Cryptography;
using Cinema.Web.Models;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

namespace Cinema.Web.Services;

public sealed class ProtectedAuthSessionStorage(ProtectedLocalStorage localStorage) : IAuthSessionStorage
{
    private const string StorageKey = "cinema.auth.session";

    private readonly ProtectedLocalStorage _localStorage = localStorage;

    public async Task<AuthSession?> Get()
    {
        try
        {
            var result = await _localStorage.GetAsync<AuthSession>(StorageKey);
            return result.Success ? result.Value : null;
        }
        catch (CryptographicException)
        {
            await Delete();
            return null;
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
    }

    public async Task Set(AuthSession session)
    {
        try
        {
            await _localStorage.SetAsync(StorageKey, session);
        }
        catch (JSDisconnectedException)
        {
            // Circuit disconnected while persisting session.
        }
    }

    public async Task Delete()
    {
        try
        {
            await _localStorage.DeleteAsync(StorageKey);
        }
        catch (JSDisconnectedException)
        {
            // Circuit disconnected while clearing session.
        }
    }
}
