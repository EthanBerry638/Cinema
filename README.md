# Cinema

A personal cinema-tracking application built with .NET 10, PostgreSQL, and Blazor for logging cinema trips, tracking movies, writing reviews, and managing a watchlist.

## Solution Layout

- **`Cinema.Api`** — ASP.NET Core Web API, PostgreSQL persistence (EF Core 10), Identity auth, and TMDB background sync.
- **`Cinema.Web`** — Blazor Interactive Server frontend consuming `Cinema.Api`.
- **`Cinema.Api.Tests`** — API unit and Testcontainers-backed integration tests.
- **`Cinema.Web.Tests`** — Blazor component (bUnit) and frontend service tests.

## Features

### API (`Cinema.Api`)

- **Authentication**: Account registration, login, token refresh, and account management via ASP.NET Core Identity API endpoints (`/api/auth`).
- **Cinema Trips**:
  - `GET /api/me/trips` — Keyset cursor-paginated list of the authenticated user's trips, ordered newest first.
  - `GET /api/trips/{tripId}` — Retrieve a single cinema trip owned by the authenticated user.
  - `POST /api/trips` — Log a new cinema trip (movie, cinema name, format, watched time, price paid, and notes).
  - `PUT /api/trips/{tripId}` — Update an existing cinema trip owned by the authenticated user.
  - `DELETE /api/trips/{tripId}` — Delete a trip owned by the authenticated user.
- **Movies**:
  - `GET /api/movies` — Public keyset cursor-paginated movie catalog ordered by title (with UK release date and ID tie-breakers) with optional case-insensitive title search.
  - `GET /api/movies/{movieId}` — Public endpoint returning full details for a single movie.
- **TMDB Now-Playing Sync**:
  - Background worker (`NowPlayingSyncWorker`) that periodically fetches UK (`region=GB`) now-playing movies from the TMDB v3 API.
  - Batched PostgreSQL `UNNEST` + `ON CONFLICT` upsert preserving hydrated fields (`RuntimeMinutes`, `LastSyncedAt`, and `ReleaseDateUk` once synced) and skipping unchanged rows.
  - Full-set `IsNowPlayingUk` reconciliation on complete runs, with configurable startup delay, interval, page cap, and HTTP 429 `Retry-After` retry handling (`TmdbSync` settings).
- **Cross-Cutting**:
  - Request validation with FluentValidation returning RFC 7807 `ValidationProblemDetails`.
  - Centralized exception handling returning `ProblemDetails` without leaking internal error details.
  - Per-user sliding-window rate limiting on trip endpoints.
  - Fail-fast startup validation for strongly typed configuration options (`Tmdb`, `TmdbSync`, `TripRateLimit`).
  - Interactive API documentation in Development via OpenAPI and Scalar.

### Web (`Cinema.Web`)

- **Authentication UI**: `/register` and `/login` pages with client-side validation and error handling.
- **Session & API Client**: Protected browser session storage for auth tokens, automatic Bearer token injection and refresh (`AuthHeaderHandler`), and typed clients for auth and trips.

## Tech Stack

- **Backend**: .NET 10, ASP.NET Core Web API, Entity Framework Core 10, ASP.NET Core Identity
- **Frontend**: Blazor Interactive Server (.NET 10)
- **Database**: PostgreSQL 18 (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Validation & Docs**: FluentValidation, `Microsoft.AspNetCore.OpenApi`, Scalar
- **Testing**: xUnit v3 (`Microsoft.Testing.Platform`), Moq, bUnit, `WebApplicationFactory`, Testcontainers for PostgreSQL
- **Tooling**: Docker / Docker Compose, GitHub Actions CI

## Local Setup

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (pinned in `global.json`)
- [Docker](https://www.docker.com/) (used for Docker Compose and Testcontainers integration tests)
- A [TMDB API Read Access Token](https://developer.themoviedb.org/docs/getting-started) (v3 Bearer token)

### Running the API with Docker Compose

1. Create a `.env` file from the example and set `POSTGRES_PASSWORD` and `Tmdb__ReadAccessToken`:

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

1. Start PostgreSQL:

   ```bash
   docker compose up db
   ```

2. Configure `ConnectionStrings:Cinema` and `Tmdb:ReadAccessToken` for `Cinema.Api` (using `dotnet user-secrets` or `Cinema.Api/appsettings.Development.json`). You can also set `TmdbSync:Enabled` to `false` if you want to disable background syncing locally.

3. Run the API (HTTPS profile listens on `https://localhost:7148`):

   ```bash
   dotnet run --project Cinema.Api --launch-profile https
   ```

4. In a separate terminal, run the Blazor web app (HTTPS profile listens on `https://localhost:7063`):

   ```bash
   dotnet run --project Cinema.Web --launch-profile https
   ```

   `Cinema.Web`'s default `CinemaApi:BaseUrl` targets the Docker Compose API (`https://localhost:8081`); override it to `https://localhost:7148` when running `Cinema.Api` directly with `dotnet run`.

## Running Tests

Make sure Docker is running (API integration tests use Testcontainers with `postgres:18-alpine` and apply EF Core migrations automatically), then run all API and web tests:

```bash
dotnet test
```

## Known Limitations & Roadmap

- **In-progress domain features**: Database schema is migrated for `Movies`, `Trips`, `Reviews`, and `WatchlistItems`, with trips CRUD, movie catalog browsing/search and details, and UK now-playing TMDB sync implemented; upcoming/detail TMDB sync, reviews, and watchlist API endpoints are still to be built.
- **In-progress Blazor UI**: Login and registration pages are implemented; navigation, trips, movies, watchlist, and review pages are still to be built.
- **Docker Compose**: Only `Cinema.Api` and PostgreSQL are containerized in `compose.yaml` (`Cinema.Web` currently runs via `dotnet run`).
- **Anonymous rate limiting**: Unauthenticated requests are not rate limited yet ([#2](https://github.com/EthanBerry638/Cinema/issues/2)).
- **Health checks**: No `/health` endpoint yet.
- **Scalar auth UI**: OpenAPI does not yet register a Bearer security scheme—pass `Authorization: Bearer <token>` manually in request headers when testing authenticated routes in Scalar.

## License

This project is licensed under the [MIT License](LICENSE).
