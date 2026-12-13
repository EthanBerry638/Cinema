using Cinema.Web.Models;
using Cinema.Web.Services;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class TokenStoreTests
{
    private static readonly AuthSession SampleSession = new(
        "access-123",
        "refresh-456",
        new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero),
        "user@example.com");

    [Fact]
    public async Task Initialize_ShouldLoadSessionAndNotify_WhenSessionExistsInStorage()
    {
        var storage = new FakeAuthSessionStorage { Stored = SampleSession };
        var store = new TokenStore(storage);
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Initialize();

        Assert.True(store.IsInitialized);
        Assert.Equal(SampleSession, store.Current);
        Assert.Equal(1, changeCount);
        Assert.Equal(1, storage.GetCount);
    }

    [Fact]
    public async Task Initialize_ShouldSetNullCurrentAndMarkInitialized_WhenStorageIsEmpty()
    {
        var storage = new FakeAuthSessionStorage();
        var store = new TokenStore(storage);
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Initialize();

        Assert.True(store.IsInitialized);
        Assert.Null(store.Current);
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public async Task Initialize_ShouldDoNothing_WhenAlreadyInitialized()
    {
        var storage = new FakeAuthSessionStorage { Stored = SampleSession };
        var store = new TokenStore(storage);
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Initialize();
        await store.Initialize();

        Assert.Equal(1, storage.GetCount);
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public async Task Initialize_ShouldRemainUninitializedAndRetryLater_WhenPrerenderingThrowsInvalidOperation()
    {
        var storage = new FakeAuthSessionStorage
        {
            Stored = SampleSession,
            ThrowOnGet = new InvalidOperationException("JS interop unavailable during prerendering.")
        };
        var store = new TokenStore(storage);
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Initialize();

        Assert.False(store.IsInitialized);
        Assert.Null(store.Current);
        Assert.Equal(0, changeCount);

        storage.ThrowOnGet = null;
        await store.Initialize();

        Assert.True(store.IsInitialized);
        Assert.Equal(SampleSession, store.Current);
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public async Task Set_ShouldUpdateCurrentPersistAndNotify()
    {
        var storage = new FakeAuthSessionStorage();
        var store = new TokenStore(storage);
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Set(SampleSession);

        Assert.True(store.IsInitialized);
        Assert.Equal(SampleSession, store.Current);
        Assert.Equal(SampleSession, storage.Stored);
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public async Task Clear_ShouldRemoveSessionAndNotify()
    {
        var storage = new FakeAuthSessionStorage { Stored = SampleSession };
        var store = new TokenStore(storage);
        await store.Initialize();
        var changeCount = 0;
        store.OnChange += () => changeCount++;

        await store.Clear();

        Assert.True(store.IsInitialized);
        Assert.Null(store.Current);
        Assert.Null(storage.Stored);
        Assert.Equal(1, changeCount);
    }

    private sealed class FakeAuthSessionStorage : IAuthSessionStorage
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
}
