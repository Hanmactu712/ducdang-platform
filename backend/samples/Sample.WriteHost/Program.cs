using System.Security.Cryptography;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Hosting.Observability;
using Sample.Contracts;
using Sample.WriteHost.Accounting;
using Sample.WriteHost.CloudAdapters;
using Sample.WriteHost.Endpoints;
using Sample.WriteHost.Messaging;
using Sample.WriteHost.Payments;
using Sample.WriteHost.Persistence;
using Sample.WriteHost.Workers;

var builder = WebApplication.CreateBuilder(args);

// Attach live non-secret runtime configuration override provider before AddPlatformHost.
var runtimeConfigProvider = new RuntimeConfigOverrideProvider();
builder.Configuration.Sources.Add(new RuntimeConfigOverrideSource(runtimeConfigProvider));

// Register capability modules cleanly.
builder.Services.AddSampleWritePersistence(builder.Configuration);
builder.Services.AddSamplePayments();
builder.Services.AddSampleVietnamAccounting(builder.Configuration);
builder.Services.AddSampleWorkers();
builder.Services.AddSampleOptInCloudAdapters(builder.Configuration, SampleTopologyCatalog.WriteServiceName);
builder.Services.AddKernelEfCoreRuntimeConfig<SampleWriteDbContext, SampleRuntimeConfigCatalog>(
    SampleTopologyCatalog.WriteServiceName,
    builder.Configuration,
    runtimeConfigProvider);

// Non-secret ephemeral HMAC key for local/sample HTTP idempotency fingerprinting.
// In Staging/Production, supply a secret key ring value via AWS/GCP Secrets Manager or env var.
var idempotencyHmacKey = builder.Configuration["Idempotency:FingerprintHmacKey"]
    ?? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
var idempotencyOptions = new HttpIdempotencyOptions();
builder.Configuration.GetSection(HttpIdempotencyOptions.SectionName).Bind(idempotencyOptions);

builder.AddPlatformHost(SampleTopologyCatalog.WriteServiceName, profile =>
{
    profile.HostRole = HostRole.WriteOnly;
    profile.DatabaseSchema = SampleWriteDbContext.SchemaName;
    profile.EnableFastEndpoints = true;
    profile.EnableFileStorage = true;
    profile.EnableDistributedRateLimiting = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Redis"));
    // Keep /health/ready green in offline local/Docker runs without Firebase network access.
    profile.IncludeFirebaseJwksHealthCheck = false;
    profile.OpenApiTitle = "DucDang.Platform Sample WriteHost API";

    // Wire Wolverine messaging (Local in-memory transport by default; RabbitMQ + Postgres outbox in Docker).
    profile.ConfigureSampleWriteMessaging(builder.Services);

    // Production apps should call profile.MigrateEfCoreWithAdvisoryLock<SampleWriteDbContext>(SampleWriteDbContext.SchemaName)
    // and execute Stage-1 --migrate-only before launching replicas.
    profile.RunStartupMigrationsAsync = async (app, ct) =>
        await SampleWritePersistenceExtensions.EnsureSampleWriteSchemaAsync(app.Services, app.Configuration, ct)
            .ConfigureAwait(false);

    // Attach two-phase durable HTTP Idempotency-Key middleware after auth/lifecycle guards.
    profile.ConfigurePostAuthorizationMiddleware = app =>
        app.UseMiddleware<HttpIdempotencyMiddleware>(idempotencyOptions, SampleTopologyCatalog.WriteServiceName, idempotencyHmacKey);

    // Do NOT duplicate /health/live or /health/ready — UsePlatformHost() already calls MapKernelHealthChecks().
    profile.ConfigureAdditionalEndpoints = app =>
    {
        app.MapSampleWriteEndpoints();
        app.MapKernelAdminConfigEndpoints<SampleRuntimeConfigCatalog>(SampleTopologyCatalog.WriteServiceName);
    };
});

var app = builder.Build();
app.UsePlatformHost();
app.MapPlatformMetricsEndpoint();
return await app.RunPlatformHostAsync(args);

/// <summary>Public partial entrypoint exposed for <c>WebApplicationFactory</c> E2E tests.</summary>
public partial class Program;

namespace Sample.WriteHost
{
    /// <summary>Assembly marker type used by <c>WebApplicationFactory&lt;SampleWriteHostMarker&gt;</c>.</summary>
    public sealed class SampleWriteHostMarker;
}
