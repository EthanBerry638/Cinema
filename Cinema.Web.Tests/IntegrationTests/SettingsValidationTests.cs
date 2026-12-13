using Cinema.Web.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cinema.Web.Tests.IntegrationTests;

public sealed class SettingsValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("notavalidurl")]
    public void Startup_ShouldThrow_WhenCinemaApiBaseUrlIsInvalid(string? url)
    {
        using var baseFactory = new WebApplicationFactory<Program>();
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<CinemaApiSettings>(o => o.BaseUrl = url!)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Fact]
    public void Startup_ShouldSucceed_WhenCinemaApiBaseUrlIsValid()
    {
        using var baseFactory = new WebApplicationFactory<Program>();
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<CinemaApiSettings>(o => o.BaseUrl = "https://localhost:7148")));

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }
}
