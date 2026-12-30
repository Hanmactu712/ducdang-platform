using DucDang.Platform.Primitives.Application.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wolverine;

namespace DucDang.Platform.Messaging.Transports;

/// <summary>
/// Pluggable transport adapter translating broker-neutral <see cref="LogicalChannelDescriptor"/>
/// registrations onto a concrete message broker or local test/monolithic transport.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IMessageTransportAdapter
{
    /// <summary>Canonical provider identifier matching <see cref="BrokerTransportOptions.Provider"/>.</summary>
    string ProviderName { get; }

    /// <summary>Configures the underlying Wolverine transport for this service.</summary>
    void ConfigureTransport(
        WolverineOptions options,
        BrokerTransportOptions transportOptions,
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        string serviceName,
        IConfiguration configuration);

    /// <summary>Configures outbound publication routing for a cataloged integration event.</summary>
    void ConfigurePublish(WolverineOptions options, LogicalChannelDescriptor descriptor);

    /// <summary>Configures inbound subscription routing for a cataloged integration event and returns the logical queue/channel name.</summary>
    string ConfigureSubscription(
        WolverineOptions options,
        LogicalChannelDescriptor descriptor,
        string serviceName,
        bool useDurableInbox);

    /// <summary>Idempotently pre-declares cataloged topics, durable queues, and bindings before seed publication.</summary>
    Task PreDeclareTopologyAsync(
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        IConfiguration configuration,
        CancellationToken ct = default);

    /// <summary>Creates the readiness health check corresponding to this transport provider.</summary>
    IHealthCheck CreateHealthCheck(IServiceProvider serviceProvider);
}
