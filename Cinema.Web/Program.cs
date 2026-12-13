using Cinema.Web.Components;
using Cinema.Web.Services;
using Cinema.Web.Settings;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<CinemaApiSettings>()
    .BindConfiguration(CinemaApiSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddScoped<IAuthSessionStorage, ProtectedAuthSessionStorage>();
builder.Services.AddScoped<TokenStore>();

builder.Services.AddHttpClient<AuthService>(ConfigureApiClient);
builder.Services.AddHttpClient<TripService>(ConfigureApiClient);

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
