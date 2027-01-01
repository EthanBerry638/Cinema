using Cinema.Web.Components;
using Cinema.Web.Services;
using Cinema.Web.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<CinemaApiSettings>()
    .BindConfiguration(CinemaApiSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAuthSessionStorage, ProtectedAuthSessionStorage>();
builder.Services.AddScoped<TokenStore>();
builder.Services.AddAuthorizationCore();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, BlazorAuthorizationMiddlewareResultHandler>();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, CinemaAuthenticationStateProvider>();

builder.Services.AddHttpClient("CinemaApi");
builder.Services.AddHttpClient<AuthService>(ConfigureApiClient);

builder.Services.AddScoped(sp => new AuthHeaderHandler(
    sp.GetRequiredService<TokenStore>(),
    sp.GetRequiredService<AuthService>(),
    sp.GetRequiredService<TimeProvider>())
{
    InnerHandler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("CinemaApi")
});

builder.Services.AddScoped(sp =>
{
    var client = new HttpClient(sp.GetRequiredService<AuthHeaderHandler>(), disposeHandler: false);
    ConfigureApiClient(sp, client);
    return new TripService(client);
});

builder.Services.AddHttpClient<MovieService>(ConfigureApiClient);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
return;

static void ConfigureApiClient(IServiceProvider sp, HttpClient client)
{
    var settings = sp.GetRequiredService<IOptions<CinemaApiSettings>>().Value;
    client.BaseAddress = new Uri($"{settings.BaseUrl.TrimEnd('/')}/");
}
