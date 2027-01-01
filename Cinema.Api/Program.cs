using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Cinema.Api.Data;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Middleware;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Cinema.Api.Workers;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOptions<TmdbSettings>()
    .BindConfiguration(TmdbSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<TmdbSyncSettings>()
    .BindConfiguration(TmdbSyncSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<TripRateLimitSettings>()
    .BindConfiguration(TripRateLimitSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddValidatorsFromAssemblyContaining<MyTripsRequestValidator>();

builder.Services.AddDbContext<CinemaDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Cinema")));

builder.Services.AddIdentityApiEndpoints<User>()
    .AddEntityFrameworkStores<CinemaDbContext>();

builder.Services.AddAuthorization();

builder.Services.AddControllers(o => o.Filters.Add<ValidationActionFilter>())
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<TripService>();
builder.Services.AddScoped<MovieService>();
builder.Services.AddScoped<TmdbSyncService>();
builder.Services.AddHostedService<NowPlayingSyncWorker>();

builder.Services.AddScoped<ITripRepository, TripRepository>();
builder.Services.AddScoped<IMovieRepository, MovieRepository>();

builder.Services.AddHttpClient<ITmdbClient, TmdbClient>((sp, client) =>
{
    var settings = sp.GetRequiredService<IOptions<TmdbSettings>>().Value;
    client.BaseAddress = new Uri($"{settings.ApiBaseUrl.TrimEnd('/')}/");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.ReadAccessToken);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(TripRateLimitSettings.PolicyName, context =>
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var rateLimitSettings = context.RequestServices
            .GetRequiredService<IOptions<TripRateLimitSettings>>().Value;

        if (userId is null)
            // Anonymous users are not rate limited yet: https://github.com/EthanBerry638/Cinema/issues/2
            return RateLimitPartition.GetNoLimiter("anonymous");

        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: userId,
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = rateLimitSettings.PermitLimit,
                Window = rateLimitSettings.Window,
                SegmentsPerWindow = rateLimitSettings.SegmentsPerWindow,
                QueueLimit = 0
            });
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapGroup("/api/auth").MapIdentityApi<User>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<CinemaDbContext>().Database.MigrateAsync();
}

app.Run();
