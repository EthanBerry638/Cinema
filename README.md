# Cinema

A personal cinema-tracking web API built with .NET 10 and PostgreSQL for logging cinema trips, tracking movies, writing reviews, and managing a watchlist.

## Features

- **Authentication**: Account registration, login, and token management via ASP.NET Core Identity API endpoints (`/api/auth`).
- **Cinema Trips**:
  - `GET /api/me/trips` - Keyset cursor-paginated list of the authenticated user's trips, ordered newest first.
  - `GET /api/trips/{tripId}` - Retrieve a single cinema trip owned by the authenticated user.
  - `POST /api/trips` - Log a new cinema trip (movie, cinema name, format, watched time, price paid, and notes).
  - `PUT /api/trips/{tripId}` - Update an existing cinema trip owned by the authenticated user.
  - `DELETE /api/trips/{tripId}` - Delete a trip owned by the authenticated user.
- **Cross-Cutting**:
  - Request validation with FluentValidation returning RFC 7807 `ValidationProblemDetails`.
  - Centralized exception handling returning `ProblemDetails` without leaking internal error details.
  - Per-user sliding-window rate limiting on trip endpoints.
  - Fail-fast startup validation for strongly typed configuration options.
  - Interactive API documentation in Development via OpenAPI and Scalar.

## Tech Stack

- **Backend**: .NET 10, ASP.NET Core Web API, Entity Framework Core 10, ASP.NET Core Identity
- **Database**: PostgreSQL 18 (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Validation & Docs**: FluentValidation, `Microsoft.AspNetCore.OpenApi`, Scalar
- **Testing**: xUnit v3 (`Microsoft.Testing.Platform`), Moq, `WebApplicationFactory`, Testcontainers for PostgreSQL
- **Tooling**: Docker / Docker Compose, GitHub Actions CI

## Local Setup

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (pinned in `global.json`)
- [Docker](https://www.docker.com/) (used for Docker Compose and Testcontainers integration tests)

### Running with Docker Compose

1. Create a `.env` file from the example and set a database password:

   ```bash
   cp .env.example .env
   ```

2. Export a local HTTPS development certificate and key into `.certs/`:

   ```bash
   mkdir .certs
   dotnet dev-certs https --trust
   dotnet dev-certs https -ep .certs/cinema.pem --format Pem --no-password
   ```

   This generates `.certs/cinema.pem` and `.certs/cinema.key`, which are mounted read-only into the container by `compose.yaml`.

3. Build and start the API and PostgreSQL 18:

   ```bash
   docker compose up --build
   ```

EF Core migrations run automatically on startup in Development. Once running, interactive API docs are available at:

- Scalar UI: `https://localhost:8081/scalar/v1`
- OpenAPI JSON: `https://localhost:8081/openapi/v1.json`

### Running Directly with `dotnet`

If you prefer running the API outside Docker against the Compose Postgres database (exposed on `127.0.0.1:5432`), start only the database (`docker compose up db`), configure `ConnectionStrings:Cinema` in user secrets or `Cinema.Api/appsettings.Development.json`, and run:

```bash
dotnet run --project Cinema.Api
```

## Running Tests

Make sure Docker is running (integration tests use Testcontainers with `postgres:18-alpine` and apply EF Core migrations automatically), then run:

```bash
dotnet test
```

## Known Limitations & Roadmap

- **In-progress domain endpoints**: Database schema is migrated for `Movies`, `Trips`, `Reviews`, and `WatchlistItems`, while TMDB movie search/sync, reviews, and watchlist endpoints are still to be built.
- **Anonymous rate limiting**: Unauthenticated requests are not rate limited yet ([#2](https://github.com/EthanBerry638/Cinema/issues/2)).
- **Health checks**: No `/health` endpoint yet.
- **Scalar auth UI**: OpenAPI does not yet register a Bearer security scheme—pass `Authorization: Bearer <token>` manually in request headers when testing authenticated routes in Scalar.

## License

This project is licensed under the [MIT License](LICENSE).
