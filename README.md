# DonationHub

A donation platform API built with **ASP.NET Core (.NET 10)** using **Clean Architecture**.
Donors support campaigns, admins and campaign managers manage categories and campaigns.

## Table of Contents

- [Architecture](#architecture)
- [Prerequisites](#prerequisites)
- [Getting Started](#getting-started)
- [Secrets and Configuration](#secrets-and-configuration)
- [API Documentation (Scalar)](#api-documentation-scalar)
- [Design Decisions](#design-decisions)

## Architecture

```
DonationHub.Domain          (no external dependencies)
        ↑
DonationHub.Application     (references Domain)
        ↑
DonationHub.Infrastructure  (references Application and Domain)
        ↑
DonationHub.Api             (composition root; references Application and Infrastructure)
```

| Project | Responsibility |
|---|---|
| **Domain** | Entities, value objects, enums, domain invariants |
| **Application** | Feature folders (vertical slices), abstractions, DTOs, services |
| **Infrastructure** | EF Core, Identity, JWT, repositories, seeding |
| **Api** | Controllers, authentication setup, error handling, OpenAPI/Scalar |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server (LocalDB, Express, or a full instance)
- Visual Studio 2026 (or any editor with the .NET CLI)
- EF Core CLI tool (once):

  ```bash
  dotnet tool install --global dotnet-ef
  ```

## Getting Started

### 1. Clone and restore

```bash
git clone https://github.com/mah290/DonationHub.git
cd DonationHub
dotnet restore
```

### 2. Configure the connection string

The default in `DonationHub.Api/appsettings.json` targets LocalDB:

```json
"Database": {
  "ConnectionString": "Server=(localdb)\\MSSQLLocalDB;Database=DonationHub;Trusted_Connection=True;TrustServerCertificate=True"
}
```

For SQL Authentication, put the full connection string (with the password) in user-secrets, not in the JSON file:

```bash
dotnet user-secrets set "Database:ConnectionString" "<your-connection-string>" --project DonationHub.Api
```

### 3. Set the secrets

See [Secrets and Configuration](#secrets-and-configuration). The application **will not start** until the required secrets are set.

### 4. Apply database migrations

```bash
dotnet ef database update --project DonationHub.Infrastructure --startup-project DonationHub.Api
```

Visual Studio equivalent (Package Manager Console, Default project = `DonationHub.Infrastructure`, Startup project = `DonationHub.Api`):

```powershell
Update-Database
```

To add a new migration:

```bash
dotnet ef migrations add <MigrationName> --project DonationHub.Infrastructure --startup-project DonationHub.Api --output-dir Persistence/Migrations
```

### 5. Run

```bash
dotnet run --project DonationHub.Api --launch-profile https
```

On startup (after migrations are applied) the seeder creates:

- Roles: `Admin`, `CampaignManager`, `Donor`
- The initial Admin user (from `SeedAdmin` options)
- In **Development only**: a Campaign Manager and a Donor test user (from `SeedDevUsers`) and five categories (Health, Education, Relief, Orphans, Environment)

## Secrets and Configuration

Settings are read only through strongly-typed option classes (`IOptions<T>`) and validated at startup. If a required value is missing or invalid, the application **fails fast** with an `OptionsValidationException`.

**Never commit real secrets.** `appsettings.json` contains placeholders only (empty secret values).

### Development: `dotnet user-secrets`

The Api project already has a `UserSecretsId`. Run these from the solution folder (replace the placeholders with your own values):

```bash
# JWT signing key (at least 32 characters)
dotnet user-secrets set "Jwt:SecretKey" "<random-key-at-least-32-chars>" --project DonationHub.Api

# Seeded Admin (email defaults to admin@donationhub.local in appsettings.json)
dotnet user-secrets set "SeedAdmin:Password" "<strong-password>" --project DonationHub.Api

# Dev-only test users (Development environment only)
dotnet user-secrets set "SeedDevUsers:CampaignManagerEmail" "manager@donationhub.local" --project DonationHub.Api
dotnet user-secrets set "SeedDevUsers:CampaignManagerPassword" "<password>" --project DonationHub.Api
dotnet user-secrets set "SeedDevUsers:DonorEmail" "donor@donationhub.local" --project DonationHub.Api
dotnet user-secrets set "SeedDevUsers:DonorPassword" "<password>" --project DonationHub.Api
```

Generate a random key (PowerShell):

```powershell
$bytes = New-Object byte[] 48; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes)
```

Check what is set:

```bash
dotnet user-secrets list --project DonationHub.Api
```

> If the command cannot find `UserSecretsId`, use `--id <guid>` (the value from `DonationHub.Api.csproj`) instead of `--project`.

Password policy for all users: at least 8 characters, with an uppercase letter, a lowercase letter and a digit.

### Production: environment variables

Use `__` instead of `:`:

```
Jwt__SecretKey=...
SeedAdmin__Password=...
Database__ConnectionString=...
```

### Configuration reference

| Section | Keys | Notes |
|---|---|---|
| `Database` | `ConnectionString` | Required |
| `Jwt` | `SecretKey`, `Issuer`, `Audience`, `ExpiryMinutes` (15), `RefreshTokenExpiryDays` (7) | `SecretKey` comes from secrets |
| `SeedAdmin` | `Email`, `Password`, `FullName` | `Password` comes from secrets |
| `Donation` | `MinAmount` (1.00), `MaxAmount` (10000.00), `PendingTimeoutMinutes` (30), `DefaultCurrency` (USD) | `MaxAmount` must be >= `MinAmount` |
| `SeedDevUsers` | Manager and Donor email/password | Optional, Development only |

## API Documentation (Scalar)

In Development the API publishes an OpenAPI document and an interactive Scalar UI:

| URL | Purpose |
|---|---|
| `https://localhost:7149/scalar/v1` | Interactive documentation |
| `https://localhost:7149/openapi/v1.json` | Raw OpenAPI document |

(Ports come from `Properties/launchSettings.json`.) These endpoints are available **only in the Development environment**.

### Testing protected endpoints

1. Open `/scalar/v1`.
2. Open **Auth → `POST /api/v1/auth/login`** and send:

   ```json
   { "email": "admin@donationhub.local", "password": "<your SeedAdmin password>" }
   ```

3. Copy the `accessToken` from the response (without quotes).
4. Go to **Introduction → Authentication → Select Auth Type → Bearer** and paste the token (without the word `Bearer`).
5. Call a protected endpoint, for example `POST /api/v1/categories`.

Access tokens expire after 15 minutes (configurable). Use `POST /api/v1/auth/refresh` with the refresh token to get a new pair; each refresh token is single-use (rotation).

### Endpoints (base path `/api/v1`)

| Method | Path | Access |
|---|---|---|
| POST | `/auth/register` | Anonymous |
| POST | `/auth/login` | Anonymous |
| POST | `/auth/refresh` | Anonymous |
| POST | `/auth/logout` | Authenticated |
| GET | `/auth/me` | Authenticated |
| POST | `/admin/staff` | Admin |
| GET | `/categories`, `/categories/{id}` | Anonymous |
| POST, PUT, DELETE | `/categories`, `/categories/{id}` | Admin |

Errors are returned as ProblemDetails with a stable `code` (for example `Auth.InvalidCredentials`, `Category.HasCampaigns`).

## Design Decisions

### CQRS with MediatR

Every use case is a command (write) or a query (read) in its own vertical slice
(`Features/<Area>/<UseCase>/`): request + validator + handler. Handlers return
`Result<T>` instead of throwing; controllers only bind input, call `mediator.Send()`
and map the `Result` to an HTTP status or ProblemDetails. A `ValidationBehavior`
pipeline step runs FluentValidation before every handler.

### Automatic validation

`ValidationBehavior` runs every registered `IValidator<TRequest>` before the handler.
If any fail, the pipeline short-circuits and returns `Result.Failure` with
`Validation.Failed` and a per-property `errors` dictionary (surfaced in the ProblemDetails
`errors` field). Validators check input shape only (required, length, format, ids); business
rules (goal vs raised, duplicates, campaign state) stay in the domain and handlers.

### Why writes use Repository + Unit of Work, but reads bypass them (SRS §3.3 rule 5)

- **Commands** need tracked entities and the domain invariants that live on them.
  They load the aggregate through `IGenericRepository<T>`, call its behavior methods,
  and persist everything once via `IUnitOfWork.SaveChangesAsync()`. The repository
  never saves, so one handler's changes commit together.
- **Queries** only need a shape, not an aggregate. They read through `IReadDbContext`
  (`AsNoTracking()`) and project directly to DTOs with `.Select()`, so SQL fetches only
  the needed columns, with no change-tracking cost and no entity ever leaving the API.
  Going through a repository would add a layer with no value and a "God repository".
- `IReadDbContext` and `IAsyncQueryExecutor` live in Application so it does not depend on EF Core.

### Other decisions

- **Dependency rule:** dependencies point inward only. Domain has no NuGet packages; `DateTime.UtcNow` is never used there. Time comes from `TimeProvider`, injected in handlers.
- **Rich domain model:** private setters, factory methods, and behavior methods; domain invariants throw `DomainException` with a stable code.
- **Result pattern:** application-level failures (not found, conflict, invalid credentials...) are returned as `Result` with an `Error` code, not thrown.
- **Soft delete:** `Campaign` implements `ISoftDeletable`. A `SaveChangesInterceptor` converts deletes to updates, and a global query filter hides deleted rows (`IgnoreQueryFilters()` to include them).
- **Identity:** `ApplicationUser : IdentityUser<Guid>` lives in Infrastructure, because the Domain cannot reference Identity packages. Handlers reach it through `IIdentityService`. Other entities reference users by `Guid`.
- **Refresh tokens:** stored as SHA-256 hashes, rotated on every refresh (`RevokedAt` and `ReplacedByTokenId`), never stored in plain text. Reusing a revoked token revokes the whole chain.
- **Anti-enumeration:** login returns the same `Auth.InvalidCredentials` error for a wrong email or a wrong password.
- **Fail-fast configuration:** options use Data Annotations with `ValidateOnStart()`; secrets live in user-secrets or environment variables only.

### Result pattern and error catalogue

Expected failures (validation, not found, conflict...) are returned as `Result`/`Result<T>`
carrying an `Error(Code, Message, Type)`, never thrown. `ErrorType` maps to HTTP in one
place (`ErrorTypeExtensions.ToStatusCode`): Validation 400, Unauthorized 401, Forbidden 403,
NotFound 404, Conflict 409, PayloadTooLarge 413, UnprocessableEntity 422,
TooManyRequests 429, Failure 500. Every code in the SRS §6.1 catalogue is declared as a
static factory in its feature's `*Errors` class, and `ErrorCatalogueTests` locks each
code to its type.

### Error responses (RFC 9457)

Every failure is `application/problem+json`: `type`, `title` (human message), `status`,
`code` (catalogue code), `traceId`, and `errors` (validation only). Expected failures come
from `Result` and map via `ErrorType`; unexpected exceptions are handled by a global
`IExceptionHandler` that logs the full exception with the `traceId` and returns a generic
500 message, so no stack trace, SQL, or infrastructure detail ever reaches the client.

### Campaigns

Campaign rules live in the `Campaign` entity (`Create`, `Update`, `SoftDelete`...). Domain
violations carry catalogue codes; a `DomainExceptionBehavior` maps them to `Result` errors
(`Campaign.EndDateInPast` 422, `Campaign.GoalBelowRaised` 422, `Campaign.NotActive` 409).
Concurrent edits are detected with `RowVersion` (`Campaign.ConcurrencyConflict` 409).
Public endpoints pick the Ar/En column from `Accept-Language` (fallback `en`) and compute
`progressPercent` and `daysLeft` (via `TimeProvider`); admin endpoints return both languages.
Deleting is always soft; `FindAsync` ignores query filters, so the campaign repository
overrides `GetByIdAsync` to respect them.

### Testing

`DonationHub.UnitTests` (xUnit, Moq 4.18.4, FluentAssertions 7.0.0) follows Arrange-Act-Assert.
Repositories and the Unit of Work are mocked; time-dependent logic uses `FakeTimeProvider`
so campaign expiry and `daysLeft` are deterministic. Domain invariants, calculations,
validators, handlers, the validation pipeline and the anti-enumeration login rule are covered;
getters and EF Core itself are not tested. Run with `dotnet test`.

### Bonus features

- **Cancelled campaigns (CMP-12):** `Campaign.Cancel` is a final state (Rule 8); only Active campaigns can be cancelled.
- **Specification pattern (CMP-13):** list filters are composable `Specification<T>` objects (`And`/`Or`) that compile to
  expression trees, so EF still translates them to SQL.
- **Domain events:** entities raise events (`CampaignCompletedEvent`, `CampaignCancelledEvent`); `UnitOfWork` publishes them
  through MediatR notifications only after the save succeeds. The domain stays free of MediatR.

### Ownership and resource-based authorization

Roles gate the endpoints (`[Authorize(Roles)]`), and ownership is checked again inside the
handler (defense in depth, SRS §6.3) through `ICampaignAuthorizer`, which asks ASP.NET Core's
`IAuthorizationService` to evaluate `CampaignOwnershipRequirement` against the loaded
campaign: Admin may manage any campaign, a CampaignManager only their own. When the caller
does not own the resource the API answers `404 Campaign.NotFound`, identical to a missing id,
so resource ids cannot be probed. `GET /campaigns/mine` returns the caller's campaigns in
all statuses, paged, with both languages.

### Donations and the success transaction

A donation starts `Pending` (domain rules 3 and 4 run in `Donation.Create`). Marking it
succeeded (a temporary admin stub until Stripe in Sprint 5) updates the donation, assigns a
receipt number from a SQL Server sequence (`DN-{year}-{6 digits}`, unique even under
concurrency, plus a unique index as a safety net) and adds the amount to the campaign, all in
one `SaveChangesAsync` transaction. Domain events are published only after the commit.
A payment that arrives after the campaign expired or completed is still accepted (the donor
was charged) and logged as a warning.

`RaisedAmount` is protected by the campaign `RowVersion`: if two donations succeed at the same
time, the second save fails, the handler discards its tracked entities, reloads and retries
(up to 5 times). We chose this over `ExecuteUpdateAsync` so the "campaign completed" rule and
its event stay inside the entity instead of being duplicated in SQL; contention on a single
campaign is low, so retries are rare.

### Pagination, filtering and sorting

List endpoints return `PagedList<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`),
default page size 20, maximum 50 (a larger value is rejected with `Validation.Failed`). Paging
runs in the database (`COUNT` + `OFFSET/FETCH` via `Skip`/`Take` on `IQueryable`). Campaign
filters are composable specifications (search in the request-language title, category, status);
sorting is whitelist-only (`CampaignSortBy` and `SortDirection` enums, never a column name from the
client) with `Id` as a tie-breaker so pages stay stable.

### Caching (CMP-09)

Public reads are cached with the cache-aside pattern behind `ICacheService` (Application):
the categories list, public campaign list pages, success stories and campaign details
(sliding 2 min, absolute 10 min; lists 1 min; categories 30 min, all from `CacheOptions`).
`Cache:Provider` switches between `IMemoryCache` and `IDistributedCache` backed by Redis
(`AddStackExchangeRedisCache`, local container: `docker run -d -p 6379:6379 redis:7-alpine`).
If Redis is unavailable, reads fall back to the database (fail-open).

**Keys** contain the language and every query parameter, e.g.
`campaigns:{generation}:list:en:page=1:size=20:cat=-:status=Active:search=-:sort=CreatedAt-Desc`,
so Arabic users never receive English data. Search text is trimmed and lower-cased.

**Invalidation strategy.** `IDistributedCache` cannot delete by prefix, so each key group has a
*generation* token embedded in its keys; invalidating a group replaces its generation, and old
entries become unreachable and expire by TTL. This works identically for memory and Redis.
Invalidation is centralized in `UnitOfWork.SaveChangesAsync`: after a successful commit, any
changed `Campaign` (create, update, soft delete, cancel, status change, or a donation that
succeeded and changed `RaisedAmount`) clears the `campaigns` group (lists, success stories) and
that campaign's details group, and any changed `Category` clears the `categories` group. A failed
save (e.g. a concurrency conflict) invalidates nothing. The generation is read before the query
runs, so an invalidation that races with a load can never leave stale data readable.

User-specific data (`/donations/mine`, `/campaigns/mine`, admin endpoints) is never cached, and
error results (such as 404) are not cached.


### Localization (ar / en)

Supported cultures are `en` (default) and `ar`, resolved only from the `Accept-Language`
header (anything else falls back to `en`); the localization middleware is the first in the
pipeline so even exception responses are localized. Texts live in
`SharedResource.resx` / `SharedResource.ar.resx` (Application), not in handlers:

- **Error catalogue:** the resource key is the error code (`Campaign.NotFound`). Handlers keep
  returning static `Error`s; `ProblemFactory` translates the message at the API boundary
  with `IStringLocalizer`, filling arguments (`Donation.AmountOutOfRange`). If a key is
  missing, the English message of the `Error` is used.
- **Validation:** `ValidationBehavior` maps each FluentValidation error code to a template
  (`Validation.NotEmptyValidator`), fills its placeholders and localizes field names
  (`Property.TitleAr`).
- **Data (CMP-11):** stored data stays bilingual (Ar/En columns) and is never translated.
  Public campaign and category endpoints return a single localized `title`/`name` and
  `description` chosen by the request culture (and the cache key includes the language);
  Admin/manager endpoints return both languages.

### API versioning and rate limiting

**Versioning:** URL-segment versions (`/api/v1/...`) with `Asp.Versioning.Mvc`; controllers carry
`[ApiVersion("1.0")]` and the route `api/v{version:apiVersion}/...`. The API explorer names each
version group `v1`, `v2`..., and one OpenAPI document is registered per version
(`/openapi/v1.json`); Scalar lists one document per version.

**Rate limiting (SRS §6.4):** the built-in ASP.NET Core rate limiter (fixed window) with limits
from `RateLimitOptions` (validated on startup):

| Policy | Applies to | Default |
|---|---|---|
| `global` | all endpoints, partitioned per client IP | 100 / minute |
| `auth` | login, register, refresh, per IP | 10 / minute |
| `donations` | donation creation (checkout from Sprint 5), per user | 20 / minute |

The Stripe webhook (Sprint 5) is excluded with `[DisableRateLimiting]`. Rejected requests get
`429 Too Many Requests` with a `Retry-After` header and a localized ProblemDetails body
(`code: Common.RateLimited`). The limiter runs after authentication so the `donations` policy can
partition by the user id. Counters are kept in memory per instance; behind a reverse proxy the
forwarded client IP must be configured (`UseForwardedHeaders`), and multiple instances would need a
shared store.

### CORS

One named policy (`frontend`) built from `CorsOptions` (validated on startup). Allowed origins
come from configuration (`Cors:AllowedOrigins`, exact `scheme://host[:port]` values; production
values via environment variables), together with explicit HTTP methods and request headers.
Wildcard origins, methods and headers are rejected at startup, and `AllowAnyOrigin()` is never
used, so it can never be combined with `AllowCredentials()`. Credentials are off by default
because the JWT travels in the `Authorization` header; they can be enabled only together with the
exact origin list. The policy exposes `Location`, `Retry-After`, `Content-Language` and
`api-supported-versions` to browsers and caches preflight results (`PreflightMaxAgeSeconds`).
`UseCors` runs before authentication and rate limiting, so preflight requests are answered
without a token and error responses (401, 429...) still carry CORS headers.

### Bonus features

- **Anonymous donations (DON-11):** `isAnonymous` is set when the donation is created and cannot
  change. Public displays hide the donor's name in the SQL projection itself, so it is never loaded
  or cached; the donor and admins still see the flag on their own records.
- **Recent donors (DON-12):** `GET /campaigns/{id}/donations/recent?limit=10` lists successful
  donations (newest first) with `donorName: null` for anonymous ones. It is cached under the
  campaign's cache group, so a succeeded donation refreshes it immediately.
- **Cancelled campaigns (CMP-12)** by Admin or owner, and **Specification pattern (CMP-13)** for
  list filters: see the campaign and pagination sections.
- **API v2 (SRS §6.8):** `GET /api/v2/campaigns/{id}` returns `progress` and `schedule` as nested
  objects and omits `rowVersion`/`createdByUserId`. It reuses the v1 query (and its cache), and has
  its own OpenAPI document (`/openapi/v2.json`) listed in Scalar next to v1.


### Background jobs (Hangfire)

Hangfire runs with SQL Server storage (same connection string, own `HangFire` schema created on
first start) and an in-process server (`AddHangfireServer`). Every job is retried automatically
(`HangfireDashboard:RetryAttempts`, minimum 3) by a global filter that also logs each failure at
`Error` level with the stack trace; jobs that exhaust their retries stay `Failed` in the dashboard.

The dashboard at `/hangfire` is protected with HTTP Basic authentication (a browser cannot send a
JWT). The credentials come from `HangfireDashboardOptions`, validated on startup, with the password
supplied only through user secrets or environment variables:

    dotnet user-secrets set "HangfireDashboard:Password" "<at-least-12-characters>" --project DonationHub.Api
    # production: HangfireDashboard__Username / HangfireDashboard__Password

Credentials are compared in constant time, failed attempts are logged, and outside Development the
dashboard is read-only. The app refuses to start if the password is missing.

### Transactional email (MailKit + Mailpit)

`IEmailService` (Application) is implemented with MailKit/MimeKit in Infrastructure, configured
by `EmailOptions` (host, port, sender, TLS mode; credentials only through user secrets or
environment variables). Emails are never sent in the HTTP request: domain events
(`DonationSucceededEvent`, `CampaignCompletedEvent`) are published only after the database commit
and enqueue Hangfire jobs that carry just an id (the job loads fresh data and the recipient's
`PreferredLanguage`). A failing send throws, so the global retry filter re-runs the job at least 3
times and logs every failure at `Error`. Templates are HTML, HTML-encode every dynamic value, and
Arabic emails use `<html dir="rtl" lang="ar">`.

In Development, emails go to the local Mailpit container (nothing real is sent):

    docker run -d --name donationhub-mailpit -p 8025:8025 -p 1025:1025 axllent/mailpit
    # inbox UI: http://localhost:8025