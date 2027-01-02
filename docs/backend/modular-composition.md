# Modular Composition & Two-Stage CLI

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2027-01-01 · **Related**: [Platform Index](/overview/architecture), [Runnable Samples](/samples/)

## Declarative Bootstrap

Consuming hosts opt strictly into required capabilities through `PlatformHostProfile`:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformHost("my-service", profile =>
{
    profile.HostRole = HostRole.WriteOnly; // WriteOnly | ReadOnly | Combined
    profile.EnableFastEndpoints = true;
    profile.EnableFileStorage = true;
    profile.DatabaseSchema = "my_service";
    profile.IncludeFirebaseJwksHealthCheck = false; // offline local/Docker runs
});
var app = builder.Build();
app.UsePlatformHost(); // Automatically maps /health/live and /health/ready
return await app.RunPlatformHostAsync(args);
```

- **Zero unused connections**: disabled capabilities (GraphQL, WebSockets, distributed rate limiting, cloud-broker live invalidation, storage) open zero sockets.
- **Conditional Redis validation**: Staging/Production requires `ConnectionStrings:Redis` (or `Redis:ConnectionString`) **strictly** when `EnableGraphQlSubscriptions`, `EnableDistributedRateLimiting`, or `EnableCloudBrokerLiveRuntimeOverrides` is enabled.
- **DI integrity**: `ValidateScopes = true` and `ValidateOnBuild = true` are always active across every environment (`Constitution B1`).
- **Do not duplicate health routes**: `UsePlatformHost()` calls `MapKernelHealthChecks()`, mapping `/health/live` and `/health/ready` automatically.

## Fixed 12-Step Pipeline

1. ForwardedHeaders
2. CorrelationId
3. Redacted RequestLogging
4. SecurityHeaders
5. CORS
6. ExceptionHandler (RFC 7807 ProblemDetails)
7. BodySizeLimit (global + per-route overrides)
8. Authentication (`SmartAuth` -> Firebase JWT Bearer)
9. RateLimiter (fail-safe distributed Redis / local fallback)
10. Authorization (named policies + Anti-CSRF + user lifecycle guards + `ConfigurePostAuthorizationMiddleware` for opt-in `HttpIdempotencyMiddleware`)
11. WebSockets (opt-in)
12. Health (`/health/live`, `/health/ready`) / FastEndpoints / GraphQL (`UsePlatformReadGraphQl`) / OpenAPI (non-prod only)

## Read-Only GraphQL Attachment (`DucDang.Platform.Read.GraphQL`)

Keep `DucDang.Platform.Hosting` free of HotChocolate dependencies by attaching schemas through `PlatformHostProfile.UsePlatformReadGraphQl(...)`:

- **Consumer schema (`/graphql`)**: query-only (`GraphQlMutationForbiddenValidator.ValidateNoMutations`), depth/cost ceilings, optional Redis subscriptions (`EnableGraphQlSubscriptions`), cursor pagination (`[UsePaging]`), filtering, and sorting.
- **Admin schema (`/graphql/admin`)**: isolated `Administrator`-gated schema using `KernelAdminQueryHelpers` (`serviceInfo`, `configSections`, `auditLogs`).
- **Bounded exports (`GET /api/v1/admin/exports/*`)**: permitted on `HostRole.ReadOnly` hosts via `MapKernelAdminObservationEndpoints` + `IKernelAdminObservationSource` + `BoundedAdminExportWriter` (requires `X-Admin-Reason`).

## Reference Sample Layout (`backend/samples/`)

| Host / Project | Role | Key Patterns Demonstrated |
| --- | --- | --- |
| `Sample.Contracts` | Shared contracts | `SampleTopologyCatalog`, `SampleRuntimeConfigCatalog`, `SampleSeedIds` (`DeterministicGuid`) |
| `Sample.WriteHost` | `HostRole.WriteOnly` (`5101`) | FastEndpoints (`SampleFastEndpoints.cs`), `HttpIdempotencyMiddleware`, `AddKernelEfCoreRuntimeConfig`, `MapKernelAdminConfigEndpoints`, `KernelQueuedWorker`, `KernelPeriodicWorker`, `BinaryRangeStream` & `SseStream` route categories |
| `Sample.ReadHost` | `HostRole.ReadOnly` (`5102`) | `UsePlatformReadGraphQl`, `SampleReadDataSeeder`, Wolverine consumers, `SampleAdminObservationSource`, CSV export |

## Two-Stage CLI Registry

- **Stage 1 (`HostCliCommandStage.PreBoot`)**: Intercepts `--migrate-only`, `migrate`, and `reconcile-streams` regardless of flag order **before** HTTP bind, runtime privilege verification, background workers, or broker listeners start. Executes ordered `IMigrationStep` items under a PostgreSQL advisory lock (`PreBootMigrationExecutor`).
- **Stage 2 (`HostCliCommandStage.HostInitialized`)**: Executes operational verbs requiring the built DI container (e.g. `resync-catalog`, JasperFx maintenance commands) via `HostCliCommandRegistry` / `IKernelHostCliRunner`.
