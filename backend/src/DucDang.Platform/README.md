# DucDang.Platform

Unified, opt-in **.NET 10** application platform consolidating 12 modular capabilities under the `DucDang.Platform.*` namespace hierarchy.

## Included Capabilities

- `DucDang.Platform.Primitives` — DDD base types, `Result`, integration-event contracts, `IBroadcastInvalidationPort`, money/rounding, topology registry.
- `DucDang.Platform.Hosting` — Thin-host 12-step ASP.NET Core pipeline, FastEndpoints, OpenAPI, JWT auth, RBAC, rate limiting, RFC 7807 errors, EF Core migration runner & privilege guard, redacted Serilog, OTLP-first OpenTelemetry.
- `DucDang.Platform.Read.GraphQL` — HotChocolate read-only GraphQL host, cursor pagination, complexity limits, Redis subscriptions.
- `DucDang.Platform.Messaging` — Broker-agnostic Wolverine conventions, durable outbox/inbox, RabbitMQ adapter, broadcast invalidation.
- `DucDang.Platform.Messaging.Aws` / `DucDang.Platform.Messaging.Gcp` — Opt-in SNS/SQS and Pub/Sub adapters.
- `DucDang.Platform.Secrets.Aws` / `DucDang.Platform.Secrets.Gcp` — Opt-in AWS Secrets Manager and GCP Secret Manager providers.
- `DucDang.Platform.Storage.S3` / `DucDang.Platform.Storage.Firebase` — Opt-in S3 and Firebase Storage adapters.
- `DucDang.Platform.Payments` — Gateway contracts, webhook verification, generic ledger aggregates, mobile IAP verification.
- `DucDang.Platform.Accounting.Vietnam` — Vietnamese e-invoice provider adapters (VNPT, MISA, Viettel) and Circular 78/133 helpers.

## Installation

### NuGet.org

```bash
dotnet add package DucDang.Platform
```

### GitHub Packages

```bash
dotnet nuget add source "https://nuget.pkg.github.com/Hanmactu712/index.json" \
  --name github-hanmactu712 \
  --username <GITHUB_USER> \
  --password <GITHUB_PAT_READ_PACKAGES> \
  --store-password-in-clear-text
dotnet add package DucDang.Platform
```

## Minimal Bootstrap

```csharp
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;

var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformHost("my-service", profile =>
{
    profile.IncludeFirebaseJwksHealthCheck = false;
});

var app = builder.Build();
app.UsePlatformHost();
app.MapPlatformMetricsEndpoint();
return await app.RunPlatformHostAsync(args);
```

All platform `IOptions<T>` classes provide safe product-agnostic C# defaults—no external `appsettings.Base.json` is required to boot.

## Documentation & License

- Docs: https://hanmactu712.github.io/ducdang-platform/
- Repository: https://github.com/Hanmactu712/ducdang-platform
- License: MIT
