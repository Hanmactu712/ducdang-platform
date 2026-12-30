using DucDang.Platform.Messaging.Transports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DucDang.Platform.Messaging.Hosting;

/// <summary>
/// Broker-agnostic readiness health check registration delegating to <see cref="IMessageTransportAdapter.CreateHealthCheck"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class MessagingHealthCheckExtensions
{
    /// <summary>Ready Tag constant.</summary>
    public const string ReadyTag = "ready";

    /// <summary>Add Kernel Broker Health Check.</summary>
    /// <param name="builder">builder.</param>
    /// <param name="name">name.</param>
    /// <returns>Operation result.</returns>
    public static IHealthChecksBuilder AddKernelBrokerHealthCheck(
        this IHealthChecksBuilder builder,
        string name = "message-broker")
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Add(new HealthCheckRegistration(
            name,
            sp =>
            {
                var adapter = sp.GetRequiredService<IMessageTransportAdapter>();
                return adapter.CreateHealthCheck(sp);
            },
            failureStatus: HealthStatus.Unhealthy,
            tags: [ReadyTag]));
    }
}
