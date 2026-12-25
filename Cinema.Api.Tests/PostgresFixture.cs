using Cinema.Api.Data;
using Cinema.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Cinema.Api.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("testdb")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    public string ConnectionString => $"{_container.GetConnectionString()};Include Error Detail=true";

    public CinemaDbContext CreateDbContext() => CreateDbContext(ConnectionString);

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public Task Seed(User[]? users = null, Movie[]? movies = null, Trip[]? trips = null) =>
        Seed(ConnectionString, users, movies, trips);

    public async Task<IsolatedPostgresDatabase> CreateIsolatedDatabase(CancellationToken ct = default)
    {
        var databaseName = $"test_{Guid.NewGuid():N}";

        await using var adminConnection = new NpgsqlConnection(ConnectionString);
        await adminConnection.OpenAsync(ct);
        await using var createCommand = adminConnection.CreateCommand();
        createCommand.CommandText = $"""CREATE DATABASE "{databaseName}";""";
        await createCommand.ExecuteNonQueryAsync(ct);

        var isolatedConnectionString = new NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = databaseName
        }.ConnectionString;

        var isolated = new IsolatedPostgresDatabase(ConnectionString, databaseName, isolatedConnectionString);

        try
        {
            await using var db = isolated.CreateDbContext();
            await db.Database.MigrateAsync(ct);
            return isolated;
        }
        catch
        {
            await isolated.DisposeAsync();
            throw;
        }
    }

    internal static CinemaDbContext CreateDbContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<CinemaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new CinemaDbContext(options);
    }

    internal static async Task Seed(
        string connectionString,
        User[]? users = null,
        Movie[]? movies = null,
        Trip[]? trips = null)
    {
        await using var db = CreateDbContext(connectionString);

        db.Users.AddRange(users ?? []);
        db.Movies.AddRange(movies ?? []);
        db.Trips.AddRange(trips ?? []);

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}

public sealed class IsolatedPostgresDatabase(
    string adminConnectionString,
    string databaseName,
    string connectionString)
    : IAsyncDisposable
{
    public string ConnectionString { get; } = connectionString;

    public CinemaDbContext CreateDbContext() => PostgresFixture.CreateDbContext(ConnectionString);

    public Task Seed(User[]? users = null, Movie[]? movies = null, Trip[]? trips = null) =>
        PostgresFixture.Seed(ConnectionString, users, movies, trips);

    public async ValueTask DisposeAsync()
    {
        await using var isolatedConnection = new NpgsqlConnection(ConnectionString);
        NpgsqlConnection.ClearPool(isolatedConnection);

        await using var adminConnection = new NpgsqlConnection(adminConnectionString);
        await adminConnection.OpenAsync();
        await using var dropCommand = adminConnection.CreateCommand();
        dropCommand.CommandText = $"""DROP DATABASE IF EXISTS "{databaseName}" WITH (FORCE);""";
        await dropCommand.ExecuteNonQueryAsync();
    }
}
