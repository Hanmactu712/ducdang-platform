# Backend Quick Start (`DucDang.Platform`)

Install `DucDang.Platform` from either **NuGet.org** or **GitHub Packages**.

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
    profile.IncludeFirebaseJwksHealthCheck = false;
    // Optional: attach Prometheus or custom OpenTelemetry exporter
    // profile.ConfigureMetrics = metrics => metrics.AddPrometheusExporter();
});

var app = builder.Build();
app.UsePlatformHost();
app.MapPlatformMetricsEndpoint();
// If ExposeInternalScrapeEndpoint=true, pass the scrape delegate:
// app.MapPlatformMetricsEndpoint((endpoints, path) => endpoints.MapPrometheusScrapingEndpoint(path));
return await app.RunPlatformHostAsync(args);
```

## 3. Configuration & Scoped RabbitMQ Credentials

All `IOptions<T>` classes ship safe product-agnostic C# defaults—no external `appsettings.Base.json` is required.
If you run with pre-provisioned RabbitMQ credentials, configure `Messaging:Transport:RabbitMq:ScopedUsernamePrefixes` (or set `AutoPreDeclareTopology` explicitly).

See [Configuration Matrix](/backend/configuration-matrix) and [Runnable Samples](/samples/).
