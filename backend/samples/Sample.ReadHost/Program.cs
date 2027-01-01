using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Messaging;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Read.GraphQL;
using Microsoft.Extensions.DependencyInjection;
using Sample.Contracts;
using Sample.ReadHost.Exports;
using Sample.ReadHost.GraphQL;
using Sample.ReadHost.Persistence;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Register shared broker-agnostic topology catalog before Wolverine startup.
PlatformTopologyRegistry.Current = SampleTopologyCatalog.Instance;
builder.Services.AddSingleton<ILogicalChannelCatalog>(SampleTopologyCatalog.Instance);
builder.Services.AddSingleton<IPlatformTopologyCatalog>(SampleTopologyCatalog.Instance);

// Attach live non-secret runtime configuration override provider.
var runtimeConfigProvider = new RuntimeConfigOverrideProvider();
builder.Configuration.Sources.Add(new RuntimeConfigOverrideSource(runtimeConfigProvider));

// Read-side persistence + admin observation source + runtime config infrastructure.
builder.Services.AddSampleReadPersistence(builder.Configuration);
builder.Services.AddScoped<IKernelAdminObservationSource, SampleAdminObservationSource>();
builder.Services.AddSingleton<Func<Guid, string, string, string?, long, DateTimeOffset, string, IIntegrationEvent>>(
    _ => (eventId, svcName, scope, sectionKey, version, occurredOnUtc, correlationId) =>
        new SampleRuntimeConfigInvalidatedIEv1(eventId, svcName, scope, sectionKey, version, occurredOnUtc, correlationId));
builder.Services.AddScoped<IRuntimeConfigInvalidationDispatcher, WolverineRuntimeConfigInvalidationDispatcher>();
builder.Services.AddKernelEfCoreRuntimeConfig<SampleReadDbContext, SampleReadRuntimeConfigCatalog>(
    SampleTopologyCatalog.ReadServiceName,
    builder.Configuration,
    runtimeConfigProvider);

var redisConnection = builder.Configuration.GetConnectionString("Redis");
var useRedisSubscriptions = !string.IsNullOrWhiteSpace(redisConnection);
if (useRedisSubscriptions)
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection!));
}

builder.AddPlatformHost(SampleTopologyCatalog.ReadServiceName, profile =>
{
    profile.HostRole = HostRole.ReadOnly;
    profile.DatabaseSchema = SampleReadDbContext.SchemaName;
    profile.EnableFastEndpoints = false;
    profile.EnableGraphQl = true;
    profile.EnableAdminGraphQl = true;
    profile.EnableGraphQlSubscriptions = useRedisSubscriptions;
    profile.EnableWebSockets = true;
    // Keep /health/ready green in offline local/Docker runs without Firebase network access.
    profile.IncludeFirebaseJwksHealthCheck = false;

    // Attach hardened consumer (/graphql) and admin (/graphql/admin) schemas via DucDang.Platform.Read.GraphQL.
    profile.UsePlatformReadGraphQl(
        configureConsumerSchema: g =>
        {
            g.AddQueryType<SampleReadQuery>()
                .AddSubscriptionType<SampleReadSubscription>()
                .AddFiltering()
                .AddSorting();

            if (useRedisSubscriptions)
            {
                g.AddRedisSubscriptions(sp => sp.GetRequiredService<IConnectionMultiplexer>());
            }
            else
            {
                g.AddInMemorySubscriptions();
            }
        },
        configureAdminSchema: g => g.AddQueryType<SampleReadAdminQuery>());

    // Subscribe to write-side integration events via Wolverine (Local locally, RabbitMQ + Postgres inbox in Docker).
    profile.UseWolverineMessaging(
        SampleReadDbContext.SchemaName,
        routes =>
        {
            routes.UsePostgresqlEfCoreDurability();
            routes.SubscribeCataloged<SampleOrderCreatedIEv1>();
            routes.SubscribeCataloged<SampleOrderRefundedIEv1>();
            routes.SubscribeCataloged<SampleInvoiceIssuedIEv1>();
            routes.SubscribeCataloged<SampleRuntimeConfigInvalidatedIEv1>();
        },
        typeof(SampleReadQuery).Assembly);

    // Ensure schema exists and idempotently seed initial orders, e-invoices, and admin audit entries.
    profile.RunStartupMigrationsAsync = async (app, ct) =>
        await SampleReadPersistenceExtensions.EnsureReadSchemaAndSeedAsync(app.Services, app.Configuration, ct)
            .ConfigureAwait(false);

    // Do NOT duplicate /health/live or /health/ready — UsePlatformHost() already calls MapKernelHealthChecks().
    profile.ConfigureAdditionalEndpoints = app =>
    {
        app.MapKernelAdminObservationEndpoints(SampleTopologyCatalog.ReadServiceName, includeActivityExport: false);
    };
});

var app = builder.Build();
app.UsePlatformHost();
app.MapPlatformMetricsEndpoint();
return await app.RunPlatformHostAsync(args);

/// <summary>Public partial entrypoint exposed for <c>WebApplicationFactory</c> E2E tests.</summary>
public partial class Program;

namespace Sample.ReadHost
{
    /// <summary>Assembly marker type used by <c>WebApplicationFactory&lt;SampleReadHostMarker&gt;</c>.</summary>
    public sealed class SampleReadHostMarker;
}
