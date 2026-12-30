# Modular Composition & Two-Stage CLI

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), `specs/059-core-backend-platform/spec.md`, `US-059-01`, `FR-059-01`, `FR-059-02`, `FR-059-15`

## Declarative Bootstrap

Consuming hosts opt strictly into required capabilities through `PlatformHostProfile`:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformHost("my-service", profile =>
{
    profile.HostRole = HostRole.WriteOnly; // WriteOnly | ReadOnly | Combined
    profile.EnableFastEndpoints = true;
    profile.DatabaseSchema = "my_service";
});
var app = builder.Build();
app.UsePlatformHost();
return await app.RunPlatformHostAsync(args);
```

- **Zero unused connections**: disabled capabilities (GraphQL, WebSockets, distributed rate limiting, cloud-broker live invalidation, storage) open zero sockets.
- **Conditional Redis validation**: Staging/Production requires `ConnectionStrings:Redis` (or `Redis:ConnectionString`) **strictly** when `EnableGraphQlSubscriptions`, `EnableDistributedRateLimiting`, or `EnableCloudBrokerLiveRuntimeOverrides` is enabled.
- **DI integrity**: `ValidateScopes = true` and `ValidateOnBuild = true` are always active across every environment (`Constitution B1`).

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
10. Authorization (named policies + Anti-CSRF + user lifecycle guards)
11. WebSockets (opt-in)
12. Health (`/health/live`, `/health/ready`) / FastEndpoints / GraphQL / OpenAPI (non-prod only)

## Two-Stage CLI Registry

- **Stage 1 (`HostCliCommandStage.PreBoot`)**: Intercepts `--migrate-only`, `migrate`, and `reconcile-streams` regardless of flag order **before** HTTP bind, runtime privilege verification, background workers, or broker listeners start. Executes ordered `IMigrationStep` items under a PostgreSQL advisory lock (`PreBootMigrationExecutor`).
- **Stage 2 (`HostCliCommandStage.HostInitialized`)**: Executes operational verbs requiring the built DI container (e.g. `resync-catalog`, JasperFx maintenance commands) via `HostCliCommandRegistry` / `IKernelHostCliRunner`.
