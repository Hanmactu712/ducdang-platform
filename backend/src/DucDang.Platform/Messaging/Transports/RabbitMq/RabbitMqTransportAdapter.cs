using System.Reflection;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Wolverine;
using Wolverine.RabbitMQ;
using ExchangeType = Wolverine.RabbitMQ.ExchangeType;

namespace DucDang.Platform.Messaging.Transports.RabbitMq;

/// <summary>
/// RabbitMQ implementation of <see cref="IMessageTransportAdapter"/>.
/// All <c>Wolverine.RabbitMQ</c> and <c>RabbitMQ.Client</c> types are isolated strictly within
/// <c>DucDang.Platform.Messaging.Transports.RabbitMq</c> (<c>BR-055-07</c>, <c>FR-055-12</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RabbitMqTransportAdapter : IMessageTransportAdapter
{
    private static readonly MethodInfo s_configurePublishMethod = typeof(RabbitMqTransportAdapter)
        .GetMethod(nameof(ConfigurePublishGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <inheritdoc />
    public string ProviderName => BrokerTransportOptions.ProviderRabbitMq;

    /// <inheritdoc />
    public void ConfigureTransport(
        WolverineOptions options,
        BrokerTransportOptions transportOptions,
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        string serviceName,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(transportOptions);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(configuration);

        var rabbitCs = configuration.GetConnectionString("RabbitMq");
        if (string.IsNullOrWhiteSpace(rabbitCs))
        {
            return;
        }

        var rabbit = options.UseRabbitMq(new Uri(rabbitCs));
        if (ShouldAutoPreDeclareTopology(rabbitCs, transportOptions))
        {
            rabbit.AutoProvision();
        }
    }

    /// <inheritdoc />
    public void ConfigurePublish(WolverineOptions options, LogicalChannelDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(descriptor);

        var generic = s_configurePublishMethod.MakeGenericMethod(descriptor.EventType);
        generic.Invoke(null, [options, descriptor]);
    }

    private static void ConfigurePublishGeneric<TEvent>(WolverineOptions options, LogicalChannelDescriptor descriptor)
        where TEvent : class, IIntegrationEvent
    {
        var rabbit = options.UseRabbitMq();
        var exchangeType = descriptor.DeliveryMode == LogicalDeliveryMode.Broadcast
            ? ExchangeType.Fanout
            : ExchangeType.Topic;

        rabbit.DeclareExchange(descriptor.TopicName, ex => ex.ExchangeType = exchangeType);

        if (descriptor.DeliveryMode == LogicalDeliveryMode.Broadcast)
        {
            options.PublishMessage<TEvent>().ToRabbitExchange(descriptor.TopicName);
        }
        else
        {
            var routingKey = descriptor.EventType.Name;
            options.PublishMessagesToRabbitMqExchange<TEvent>(descriptor.TopicName, _ => routingKey);
        }
    }

    /// <inheritdoc />
    public string ConfigureSubscription(
        WolverineOptions options,
        LogicalChannelDescriptor descriptor,
        string serviceName,
        bool useDurableInbox)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var queueName = PlatformTopologyRegistry.Current.GetDurableQueueName(serviceName, descriptor.TopicName);
        var rabbit = options.UseRabbitMq();
        var exchangeType = descriptor.DeliveryMode == LogicalDeliveryMode.Broadcast
            ? ExchangeType.Fanout
            : ExchangeType.Topic;

        rabbit.DeclareExchange(descriptor.TopicName, ex => ex.ExchangeType = exchangeType);
        rabbit.DeclareQueue(queueName);

        if (descriptor.DeliveryMode == LogicalDeliveryMode.Broadcast)
        {
            rabbit.BindExchange(descriptor.TopicName, ExchangeType.Fanout).ToQueue(queueName);
        }
        else
        {
            rabbit.BindExchange(descriptor.TopicName, ExchangeType.Topic).ToQueue(queueName, descriptor.EventType.Name);
        }

        var listener = options.ListenToRabbitQueue(queueName);
        if (useDurableInbox)
        {
            listener.UseDurableInbox();
        }

        return queueName;
    }

    /// <summary>
    /// Configures an ephemeral exclusive auto-delete per-replica RabbitMQ queue for intra-service broadcasts.
    /// </summary>
    public static string ConfigureEphemeralSubscription(
        WolverineOptions options,
        string topicName,
        string serviceName,
        string? replicaId = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(topicName);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var resolvedReplicaId = string.IsNullOrWhiteSpace(replicaId) ? Guid.NewGuid().ToString("N") : replicaId.Trim();
        var queueName = $"{topicName.Trim()}.{resolvedReplicaId}";
        var rabbit = options.UseRabbitMq();
        rabbit.DeclareExchange(topicName, ex => ex.ExchangeType = ExchangeType.Fanout);
        rabbit.DeclareQueue(queueName, q =>
        {
            q.IsDurable = false;
            q.AutoDelete = true;
            q.IsExclusive = true;
        });
        rabbit.BindExchange(topicName, ExchangeType.Fanout).ToQueue(queueName);
        options.ListenToRabbitQueue(queueName).ProcessInline();
        return queueName;
    }

    /// <inheritdoc />
    public async Task PreDeclareTopologyAsync(
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(configuration);

        var transportOptions = new BrokerTransportOptions();
        configuration.GetSection(BrokerTransportOptions.SectionName).Bind(transportOptions);
        if (!transportOptions.PreDeclareTopologyOnStartup)
        {
            return;
        }

        var bootstrapCs = !string.IsNullOrWhiteSpace(transportOptions.TopologyBootstrapConnectionString)
            ? transportOptions.TopologyBootstrapConnectionString
            : configuration.GetConnectionString("RabbitMq");

        if (string.IsNullOrWhiteSpace(bootstrapCs) || !Uri.TryCreate(bootstrapCs, UriKind.Absolute, out var rabbitUri))
        {
            return;
        }

        // Scoped runtime credentials rely on pre-provisioned topology definitions and only declare own ephemeral queues.
        if (string.IsNullOrWhiteSpace(transportOptions.TopologyBootstrapConnectionString)
            && !ShouldAutoPreDeclareTopology(bootstrapCs, transportOptions))
        {
            return;
        }

        var factory = new ConnectionFactory
        {
            Uri = rabbitUri,
            AutomaticRecoveryEnabled = false
        };

        await using var conn = await factory.CreateConnectionAsync("platform-topology-predeclare", ct).ConfigureAwait(false);
        await using var channel = await conn.CreateChannelAsync(cancellationToken: ct).ConfigureAwait(false);

        var declaredTopics = new HashSet<string>(StringComparer.Ordinal);
        foreach (var descriptor in catalog)
        {
            if (descriptor.PublisherRule == PublisherRule.SelfService)
            {
                continue;
            }

            if (declaredTopics.Add(descriptor.TopicName))
            {
                var exType = descriptor.DeliveryMode == LogicalDeliveryMode.Broadcast
                    ? global::RabbitMQ.Client.ExchangeType.Fanout
                    : global::RabbitMQ.Client.ExchangeType.Topic;
                await channel.ExchangeDeclareAsync(descriptor.TopicName, exType, durable: true, autoDelete: false, cancellationToken: ct)
                    .ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public IHealthCheck CreateHealthCheck(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var logger = serviceProvider.GetService<ILogger<RabbitMqTransportAdapter>>();
        return new RabbitMqBrokerHealthCheck(configuration, logger);
    }

    /// <summary>
    /// Determines whether RabbitMQ topology auto-provisioning and startup pre-declaration should run for <paramref name="connectionString"/>.
    /// </summary>
    /// <param name="connectionString">RabbitMQ AMQP connection URI.</param>
    /// <param name="transportOptions">Resolved broker transport options.</param>
    /// <returns><see langword="true"/> when auto-provisioning / pre-declaration should run; otherwise <see langword="false"/>.</returns>
    public static bool ShouldAutoPreDeclareTopology(string connectionString, BrokerTransportOptions transportOptions)
    {
        ArgumentNullException.ThrowIfNull(transportOptions);

        var rabbitOptions = transportOptions.RabbitMq ?? new RabbitMqTransportOptions();
        if (rabbitOptions.AutoPreDeclareTopology.HasValue)
        {
            return rabbitOptions.AutoPreDeclareTopology.Value;
        }

        if (rabbitOptions.ScopedUsernamePrefixes.Count == 0
            || !Uri.TryCreate(connectionString, UriKind.Absolute, out var uri)
            || string.IsNullOrWhiteSpace(uri.UserInfo))
        {
            return true;
        }

        var separatorIndex = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
        var rawUsername = separatorIndex >= 0 ? uri.UserInfo[..separatorIndex] : uri.UserInfo;
        var username = Uri.UnescapeDataString(rawUsername);
        if (string.IsNullOrWhiteSpace(username))
        {
            return true;
        }

        foreach (var prefix in rabbitOptions.ScopedUsernamePrefixes)
        {
            if (!string.IsNullOrWhiteSpace(prefix)
                && username.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class RabbitMqBrokerHealthCheck(
        IConfiguration configuration,
        ILogger<RabbitMqTransportAdapter>? logger) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            var rabbitCs = configuration.GetConnectionString("RabbitMq");
            if (string.IsNullOrWhiteSpace(rabbitCs))
            {
                return HealthCheckResult.Unhealthy("ConnectionStrings:RabbitMq is not configured.");
            }

            try
            {
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(rabbitCs),
                    AutomaticRecoveryEnabled = false
                };
                await using var conn = await factory.CreateConnectionAsync("platform-healthcheck", cancellationToken)
                    .ConfigureAwait(false);
                return conn.IsOpen
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("RabbitMQ connection is closed.");
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "RabbitMQ readiness health check failed.");
                return HealthCheckResult.Unhealthy("RabbitMQ readiness check failed.", ex);
            }
        }
    }
}
