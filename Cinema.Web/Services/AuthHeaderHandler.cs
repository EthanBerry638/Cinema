using System.Net;
using System.Net.Http.Headers;
using Cinema.Web.DTOs;
using Cinema.Web.Models;

namespace Cinema.Web.Services;

public sealed class AuthHeaderHandler(
    TokenStore tokenStore,
    AuthService authService,
    TimeProvider timeProvider) : DelegatingHandler
{
    private static readonly TimeSpan RefreshBuffer = TimeSpan.FromMinutes(1);

    private readonly TokenStore _tokenStore = tokenStore;
    private readonly AuthService _authService = authService;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var session = _tokenStore.Current;
        if (session is null)
            return await base.SendAsync(request, cancellationToken);

        var didRefresh = false;
        if (IsExpiringSoon(session))
        {
            var refreshed = await TryRefresh(session, cancellationToken);
            if (refreshed is not null)
            {
                session = refreshed;
                didRefresh = true;
            }
            else if (_tokenStore.Current is null)
            {
                return await base.SendAsync(request, cancellationToken);
            }
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized || didRefresh)
            return response;

        var retrySession = await TryRefresh(session, cancellationToken);
        if (retrySession is null)
            return response;

        response.Dispose();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", retrySession.AccessToken);
        return await base.SendAsync(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _refreshLock.Dispose();

        base.Dispose(disposing);
    }

    private bool IsExpiringSoon(AuthSession session) =>
        session.ExpiresAtUtc <= _timeProvider.GetUtcNow().Add(RefreshBuffer);

    private async Task<AuthSession?> TryRefresh(AuthSession failedSession, CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct);
        try
        {
            var current = _tokenStore.Current;
            if (current is null)
                return null;

            if (current.AccessToken != failedSession.AccessToken)
                return current;

            var result = await _authService.Refresh(new RefreshRequest(current.RefreshToken), ct);
            if (result is { IsSuccess: true, Data: not null })
            {
                var updated = new AuthSession(
                    result.Data.AccessToken,
                    result.Data.RefreshToken,
                    _timeProvider.GetUtcNow().AddSeconds(result.Data.ExpiresIn),
                    current.Email);

                await _tokenStore.Set(updated);
                return updated;
            }

            if (result.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                await _tokenStore.Clear();

            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }
}
