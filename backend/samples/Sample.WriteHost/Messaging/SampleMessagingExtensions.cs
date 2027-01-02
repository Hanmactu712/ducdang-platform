using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Messaging;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Sample.Contracts;

namespace Sample.WriteHost.Messaging;

/// <summary>
/// Configures <c>DucDang.Platform.Messaging</c> (Wolverine + transactional outbox + broker topology)
/// on <c>Sample.WriteHost</c>, switching cleanly between <c>Local</c> (zero-Docker) and <c>RabbitMq</c> (Docker Compose).
/// </summary>
public static class SampleMessagingExtensions
{
    /// <summary>Registers <see cref="SampleTopologyCatalog"/> and Wolverine messaging on the host profile.</summary>
    public static PlatformHostProfile ConfigureSampleWriteMessaging(
        this PlatformHostProfile profile,
        IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(services);

        // Register broker-agnostic catalog both in DI and in PlatformTopologyRegistry.
        PlatformTopologyRegistry.Current = SampleTopologyCatalog.Instance;
        services.AddSingleton<ILogicalChannelCatalog>(SampleTopologyCatalog.Instance);
        services.AddSingleton<IPlatformTopologyCatalog>(SampleTopologyCatalog.Instance);

        // Factory used by RuntimeConfigMutationService and WolverineRuntimeConfigInvalidationDispatcher
        // to emit broadcast invalidation events without coupling DucDang.Platform to Sample.Contracts.
        services.AddSingleton<Func<Guid, string, string, string?, long, DateTimeOffset, string, IIntegrationEvent>>(
            _ => (eventId, svcName, scope, sectionKey, version, occurredOnUtc, correlationId) =>
                new SampleRuntimeConfigInvalidatedIEv1(eventId, svcName, scope, sectionKey, version, occurredOnUtc, correlationId));

        services.AddScoped<IRuntimeConfigInvalidationDispatcher, WolverineRuntimeConfigInvalidationDispatcher>();

        profile.UseWolverineMessaging(
            Persistence.SampleWriteDbContext.SchemaName,
            routes =>
            {
                // Activates Wolverine PostgreSQL + EF Core transactional outbox when Postgres is configured.
                routes.UsePostgresqlEfCoreDurability();

                routes.PublishCataloged<SampleOrderCreatedIEv1>();
                routes.PublishCataloged<SampleOrderRefundedIEv1>();
                routes.PublishCataloged<SampleInvoiceIssuedIEv1>();
                routes.PublishCataloged<SampleRuntimeConfigInvalidatedIEv1>();
            },
            typeof(SampleMessagingExtensions).Assembly);

        return profile;
    }
}
