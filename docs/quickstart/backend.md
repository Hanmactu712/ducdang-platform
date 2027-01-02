# Backend Quick Start (`DucDang.Platform`)

Install `DucDang.Platform` from either **NuGet.org** or **GitHub Packages**, or run the refactored two-host reference samples directly under `backend/samples/`.

## 1. Install

### NuGet.org

```bash
dotnet add package DucDang.Platform
```

### GitHub Packages

```bash
dotnet nuget add source "https://nuget.pkg.github.com/Hanmactu712/index.json" \
  --name github-hanmactu712 \
  --username `<GITHUB_USER>` \
  --password `<GITHUB_PAT_READ_PACKAGES>`
dotnet add package DucDang.Platform
```

## 2. Minimal Bootstrap

```csharp
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;

var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformHost("my-service", profile =>
{
    // Disable Firebase JWKS readiness check for offline local/Docker runs.
    profile.IncludeFirebaseJwksHealthCheck = false;
    // Optional: attach Prometheus or custom OpenTelemetry exporter
    // profile.ConfigureMetrics = metrics => metrics.AddPrometheusExporter();
});

var app = builder.Build();
app.UsePlatformHost(); // Already maps /health/live and /health/ready
app.MapPlatformMetricsEndpoint();
// If ExposeInternalScrapeEndpoint=true, pass the scrape delegate:
// app.MapPlatformMetricsEndpoint((endpoints, path) => endpoints.MapPrometheusScrapingEndpoint(path));
return await app.RunPlatformHostAsync(args);
```

## 3. Essential Startup Requirements

- **No external base file required**: All `IOptions<T>` classes ship safe C# defaults (see `backend/samples/appsettings.Base.sample.json` for a sanitized template).
- **`Firebase:ProjectId`**: Required in `Development`, `Staging`, and `Production` (not required in `Testing`/`IntegrationTest`).
- **Endpoint policies**: `KernelEndpointPolicyValidator` fails startup if any endpoint lacks a named policy (`AuthenticatedUser`, `NonAnonymousUser`, `Administrator`) or an explicit entry in `Authorization:AnonymousAllowList`.
- **Messaging transport**: Configure `ConnectionStrings:RabbitMq` or set `Messaging:Transport:Provider=Local` outside automated tests.

## 4. Run the Reference Samples

```bash
# Full PostgreSQL + RabbitMQ + Redis stack
docker compose -f backend/samples/docker-compose.yml up --build

# Or zero-Docker (InMemory EF Core + Local transport)
dotnet run --project backend/samples/Sample.WriteHost/Sample.WriteHost.csproj --urls http://localhost:5101
dotnet run --project backend/samples/Sample.ReadHost/Sample.ReadHost.csproj --urls http://localhost:5102

# Verify end-to-end sample tests
dotnet test backend/samples/Sample.E2E.Tests/Sample.E2E.Tests.csproj -c Release
```

See [Configuration Matrix](/backend/configuration-matrix) and [Runnable Samples](/samples/).
