# ADR-047-01: Shared Kernel Infrastructure Consolidation and Thin-Host Architecture

> **Status**: Accepted · **Owner**: Platform / Architecture · **Last updated**: 2026-11-21 · **Related**: `specs/047-kernel-infrastructure-consolidation/spec.md`, FR-047-01..45, BR-047-01..05, Constitution IV, Constitution VI, Constitution IX

## Status

Accepted

## Context

Each DucDang Platform backend microservice (`identity`, `agent-workspace`, `inference-orchestrator`, `ledger`, `notification`) previously reimplemented 65–140 lines of `Program.cs` composition and cross-cutting infrastructure: CORS, Firebase/Internal authentication, rate limiting, security headers, RFC 7807 error mapping, request body-size bounds, Serilog redaction, OTel exporters, RabbitMQ topology/Wolverine retries, EF Core startup migrations, and local file storage. Drift between services caused security and reliability regressions (`BUG-047-01` through `BUG-047-14`) and coupled `Platform.Kernel` domain abstractions to ASP.NET Core packages.

## Decision

1. **Split Domain Kernel from Infrastructure Hosting**:
   - `Platform.Kernel` targets pure .NET 9 BCL with zero third-party or `Microsoft.AspNetCore.*` package references, enforced by NetArchTest domain-purity rules across all 5 services (`SC-047-04`).
   - `Platform.Kernel.Infrastructure` owns all HTTP pipeline, security, rate limiting, redaction, OTel, FileStorage, GraphQL, OpenAPI, and advisory-lock migration infrastructure.
   - `Platform.Messaging.Wolverine` owns `PlatformTopologyCatalog`, pre-deserialization envelope bounds (`KernelIncomingEnvelopeValidator`), `EnvelopeRetentionCleanupWorker`, and `UseWolverineMessaging(...)`.
2. **Thin-Host Bootstrap (`AddPlatformKernelHost` / `UsePlatformKernelHost` / `RunPlatformKernelHostAsync`)**:
   - Services declare capabilities via `KernelHostProfile` and keep `Program.cs` composition under 40 lines (`SC-047-01`).
   - Startup enforces `ValidateScopes = true`, `ValidateOnBuild = true`, `ValidateOnStart` on all Kernel option groups, `KernelEndpointPolicyValidator` (rejecting bare `[Authorize]` or undocumented anonymous endpoints), and `KernelSecretFileSourceGuard` (rejecting committed secret literals outside `Development`/`Testing`).
3. **12-Step Fixed Middleware Order (`FR-047-03`)**:
   - `ForwardedHeaders` -> `CorrelationIdMiddleware` -> Redacted `SerilogRequestLogging` -> `SecurityHeadersMiddleware` -> `Cors` -> `KernelExceptionHandlerMiddleware` -> `KernelBodySizeLimitMiddleware` -> `Authentication` -> `RateLimiter` -> `Authorization` -> `WebSockets` (optional) -> Health / FastEndpoints / GraphQL / OpenAPI.

## Alternatives

| Option | Pros | Cons |
| ------ | ---- | ---- |
| Per-service copy-paste helpers | Quick local tweaks | Recurring security/pipeline drift (`BUG-047-01`..`14`) |
| Shared NuGet template without host orchestrator | Partial reuse | Middleware order and startup validation still drift per service |
| Split Pure `Platform.Kernel` + Unified `KernelHostBuilderExtensions` | Uniform security/observability invariants, thin `Program.cs`, NetArchTest domain purity | Requires disciplined capability opt-in via `KernelHostProfile` |

## Consequences

- **Positive**: Eliminates duplicated infra boilerplate across all 5 services (`SC-047-02`), locks middleware ordering and auth fail-fast checks, and provides `PlatformConformanceTestBase<TProgram>` as a single cross-service verification harness.
- **Negative / trade-offs**: New cross-cutting capabilities must be designed on `KernelHostProfile` and verified against all 5 conformance suites.
- **Follow-ups**: Keep `docs/operations/runbooks/` and service ops pages aligned as new Kernel toggles are added.
