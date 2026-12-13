using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Cinema.Web.Services;

public sealed class CinemaAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private const string AuthenticationType = "Bearer";

    private readonly TokenStore _tokenStore;

    public CinemaAuthenticationStateProvider(TokenStore tokenStore)
    {
        _tokenStore = tokenStore;
        _tokenStore.OnChange += HandleTokenStoreChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var session = _tokenStore.Current;
        if (session is null)
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, session.Email),
                new Claim(ClaimTypes.Email, session.Email)
            ],
            AuthenticationType);

        return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
    }

    public void Dispose()
    {
        _tokenStore.OnChange -= HandleTokenStoreChanged;
    }

    private void HandleTokenStoreChanged() =>
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
