using System.Reflection;
using System.Text.Json;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Messaging.Middleware;
using DucDang.Platform.Messaging.Outbox;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Messaging.Transports.Local;
using DucDang.Platform.Messaging.Transports.RabbitMq;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Messaging.Workers;
using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.FluentValidation;
using Wolverine.Persistence.Durability;
using Wolverine.Postgresql;
using Wolverine.RDBMS;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace DucDang.Platform.Messaging;

/// <summary>
/// Deterministic naming helper for ephemeral per-replica runtime invalidation queues (<c>ADR-050-02</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class EphemeralFanoutQueueNaming
{
    /// <summary>Build.</summary>
    /// <param name="serviceName">service Name.</param>
    /// <param name="replicaId">replica Id.</param>
    /// <returns>Operation result.</returns>
    public static string Build(string serviceName, string? replicaId = null)
    {
        var topicName = PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(serviceName);
        return BuildFromTopic(topicName, replicaId);
    }

    /// <summary>Build From Topic.</summary>
    /// <param name="topicName">topic Name.</param>
    /// <param name="replicaId">replica Id.</param>
    /// <returns>Operation result.</returns>
    public static string BuildFromTopic(string topicName, string? replicaId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topicName);
        var resolvedReplicaId = string.IsNullOrWhiteSpace(replicaId)
            ? Guid.NewGuid().ToString("N")
            : replicaId.Trim();
        return $"{topicName.Trim()}.{resolvedReplicaId}";
    }
}

/// <summary>
/// Callback notified when broker connectivity recovers so ephemeral fanout replicas
/// run full DB hydration and never retain stale cached overrides across disconnects (<c>ADR-050-02</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeInvalidationReconnectNotifier
{
    /// <summary>On Broker Reconnected Async.</summary>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    Task OnBrokerReconnectedAsync(CancellationToken ct = default);
}

/// <summary>
/// Coordinates broker-reconnect notifications across all registered
/// <see cref="IRuntimeInvalidationReconnectNotifier"/> instances.
/// </summary>
/// <remarks>
/// Thread safety: iterates registered notifiers defensively without letting one failure block remaining subscribers.
/// </remarks>
public interface IRuntimeInvalidationReconnectCoordinator
{
    /// <summary>Notify Reconnected Async.</summary>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    Task NotifyReconnectedAsync(CancellationToken ct = default);
}

internal sealed class RuntimeInvalidationReconnectCoordinator(
    IEnumerable<IRuntimeInvalidationReconnectNotifier> notifiers,
    ILogger<RuntimeInvalidationReconnectCoordinator>? logger = null) : IRuntimeInvalidationReconnectCoordinator
{
    public async Task NotifyReconnectedAsync(CancellationToken ct = default)
    {
        foreach (var notifier in notifiers)
        {
            try
            {
                await notifier.OnBrokerReconnectedAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    ex,
                    "Runtime invalidation reconnect notifier {NotifierType} failed; continuing remaining notifiers.",
                    notifier.GetType().Name);
            }
        }
    }
}

/// <summary>
/// Broker-agnostic configuration context passed to <see cref="WolverineConventions.AddPlatformMessaging"/> callbacks.
/// </summary>
public sealed class KernelMessagingRouteBuilder(
    WolverineOptions wolverineOptions,
    string serviceName,
    string databaseSchema,
    IConfiguration configuration,
    IMessageTransportAdapter transportAdapter,
    bool isExternalBrokerActive,
    KernelSubscribedMessageSet subscribedMessageSet)
{
    /// <summary>Options.</summary>
    public WolverineOptions Options { get; } = wolverineOptions;
    /// <summary>Service Name.</summary>
    public string ServiceName { get; } = serviceName;
    /// <summary>Database Schema.</summary>
    public string DatabaseSchema { get; } = databaseSchema;
    /// <summary>Configuration.</summary>
    public IConfiguration Configuration { get; } = configuration;
    /// <summary>Transport Adapter.</summary>
    public IMessageTransportAdapter TransportAdapter { get; } = transportAdapter;
    /// <summary>Is External Broker Active.</summary>
    public bool IsExternalBrokerActive { get; } = isExternalBrokerActive;

    /// <summary>Configures PostgreSQL + EF Core durable outbox/inbox in <see cref="DatabaseSchema"/> when a PostgreSQL connection string is present.</summary>
    public KernelMessagingRouteBuilder UsePostgresqlEfCoreDurability(
        bool autoApplyTransactions = true,
        string connectionStringName = "DefaultConnection")
    {
        var cs = Configuration.GetConnectionString(connectionStringName)
            ?? Configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(cs)
            && !cs.Contains("DataSource=", StringComparison.OrdinalIgnoreCase))
        {
            Options.PersistMessagesWithPostgresql(cs, DatabaseSchema);
            Options.UseEntityFrameworkCoreTransactions();
            if (autoApplyTransactions)
            {
                Options.Policies.AutoApplyTransactions();
            }

            Options.Policies.UseDurableInboxOnAllListeners();
            Options.Policies.UseDurableOutboxOnAllSendingEndpoints();
        }

        return this;
    }

    /// <summary>Publishes a cataloged <see cref="IIntegrationEvent"/> through the configured <see cref="IMessageTransportAdapter"/>.</summary>
    public KernelMessagingRouteBuilder PublishCataloged<TEvent>()
        where TEvent : class, IIntegrationEvent
    {
        if (!IsExternalBrokerActive)
        {
            return this;
        }

        if (!PlatformTopologyRegistry.Current.TryGetLogicalChannel(typeof(TEvent), out var descriptor) || descriptor is null)
        {
            throw new InvalidOperationException($"Integration event '{typeof(TEvent).FullName}' is not registered in PlatformTopologyRegistry.Current.");
        }

        var resolvedDescriptor = typeof(TEvent) == PlatformTopologyRegistry.Current.RuntimeInvalidationEventType
            ? descriptor with { TopicName = PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(ServiceName) }
            : descriptor;

        TransportAdapter.ConfigurePublish(Options, resolvedDescriptor);
        return this;
    }

    /// <summary>Subscribes to a cataloged <see cref="IIntegrationEvent"/> via the configured <see cref="IMessageTransportAdapter"/>.</summary>
    public string SubscribeCataloged<TEvent>(bool useDurableInbox = true)
        where TEvent : class, IIntegrationEvent
    {
        subscribedMessageSet.Types.Add(typeof(TEvent));

        if (!PlatformTopologyRegistry.Current.TryGetLogicalChannel(typeof(TEvent), out var descriptor) || descriptor is null)
        {
            throw new InvalidOperationException($"Integration event '{typeof(TEvent).FullName}' is not registered in PlatformTopologyRegistry.Current.");
        }

        if (typeof(TEvent) == PlatformTopologyRegistry.Current.RuntimeInvalidationEventType)
        {
            var topicName = PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(ServiceName);
            return IsExternalBrokerActive && TransportAdapter is RabbitMqTransportAdapter
                ? RabbitMqTransportAdapter.ConfigureEphemeralSubscription(Options, topicName, ServiceName)
                : EphemeralFanoutQueueNaming.BuildFromTopic(topicName);
        }

        return IsExternalBrokerActive
            ? TransportAdapter.ConfigureSubscription(Options, descriptor, ServiceName, useDurableInbox)
            : PlatformTopologyRegistry.Current.GetDurableQueueName(ServiceName, descriptor.TopicName);
    }

    /// <summary>Registers handler assemblies for Wolverine discovery.</summary>
    public KernelMessagingRouteBuilder IncludeHandlersFrom(params Assembly[] assemblies)
    {
        foreach (var assembly in assemblies)
        {
            Options.Discovery.IncludeAssembly(assembly);
        }

        return this;
    }

    /// <summary>Records an integration event type as explicitly subscribed by this service.</summary>
    public KernelMessagingRouteBuilder SubscribeTo<TEvent>() where TEvent : class, IIntegrationEvent
    {
        subscribedMessageSet.Types.Add(typeof(TEvent));
        return this;
    }
}

/// <summary>
/// Authoritative Wolverine conventions and broker-agnostic Kernel messaging registration.
/// Enforces Constitution B4/B5 middleware ordering and transport adapter isolation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class WolverineConventions
{
    /// <summary>Configure platform messaging conventions.</summary>
    /// <param name="opts">opts.</param>
    /// <param name="handlerAssemblies">handler Assemblies.</param>
    public static void ConfigurePlatform(this WolverineOptions opts, params Assembly[] handlerAssemblies) =>
        ConfigurePlatform(opts, new KernelMessagingOptions(), serviceName: null, handlerAssemblies);

    /// <summary>Configure platform messaging conventions.</summary>
    /// <param name="opts">opts.</param>
    /// <param name="messagingOptions">messaging Options.</param>
    /// <param name="handlerAssemblies">handler Assemblies.</param>
    public static void ConfigurePlatform(
        this WolverineOptions opts,
        KernelMessagingOptions messagingOptions,
        params Assembly[] handlerAssemblies) =>
        ConfigurePlatform(opts, messagingOptions, serviceName: null, handlerAssemblies);

    /// <summary>Configure platform messaging conventions.</summary>
    /// <param name="opts">opts.</param>
    /// <param name="messagingOptions">messaging Options.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="handlerAssemblies">handler Assemblies.</param>
    public static void ConfigurePlatform(
        this WolverineOptions opts,
        KernelMessagingOptions messagingOptions,
        string? serviceName,
        params Assembly[] handlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(opts);
        ArgumentNullException.ThrowIfNull(messagingOptions);

        foreach (var assembly in handlerAssemblies)
        {
            opts.Discovery.IncludeAssembly(assembly);
        }

        if (opts.DefaultSerializer is not KernelSizeBoundedMessageSerializer)
        {
            opts.DefaultSerializer = new KernelSizeBoundedMessageSerializer(opts.DefaultSerializer, messagingOptions);
        }

        opts.Policies.AddMiddleware(typeof(CorrelationIdMiddleware));
        opts.Policies.AddMiddleware(typeof(LoggingMiddleware));
        opts.Policies.AddMiddleware(typeof(KernelIncomingEnvelopeValidator));
        opts.MetadataRules.Add(new OutgoingEnvelopeMetadataRule(serviceName));
        opts.UseFluentValidation();

        opts.Policies.OnException<OversizedEnvelopeException>().MoveToErrorQueue();
        opts.Policies.OnException<UnknownEnvelopeException>().MoveToErrorQueue();
        opts.Policies.OnException<InvalidIntegrationEventMetadataException>().MoveToErrorQueue();
        opts.Policies.OnException<JsonException>().MoveToErrorQueue();
        opts.Policies.Add(new AsyncConsumerValidationExceptionPolicy());

        var delays = messagingOptions.RetryCooldownMs is { Length: > 0 } configured && configured.All(x => x > 0)
            ? configured.Select(ms => TimeSpan.FromMilliseconds(ms)).ToArray()
            : [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(800)];

        opts.Policies.OnException<TimeoutException>().Or<HttpRequestException>().Or<IOException>()
            .RetryWithCooldown(delays)
            .Then.MoveToErrorQueue();
    }

    /// <summary>Use Wolverine Messaging.</summary>
    /// <param name="profile">profile.</param>
    /// <param name="databaseSchema">database Schema.</param>
    /// <param name="configureRoutes">configure Routes.</param>
    /// <param name="handlerAssemblies">handler Assemblies.</param>
    /// <returns>Operation result.</returns>
    public static PlatformHostProfile UseWolverineMessaging(
        this PlatformHostProfile profile,
        string databaseSchema,
        Action<KernelMessagingRouteBuilder> configureRoutes,
        params Assembly[] handlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseSchema);
        ArgumentNullException.ThrowIfNull(configureRoutes);

        profile.DatabaseSchema ??= databaseSchema;
        profile.ConfigureMessaging = (host, cfg, env) =>
            host.AddPlatformMessaging(
                profile.ServiceName,
                databaseSchema,
                cfg,
                env,
                configureRoutes,
                handlerAssemblies);
        profile.RunHostCliAsync = (app, args) => app.RunJasperFxCommands(args);
        return profile;
    }

    /// <summary>Registers platform messaging conventions and transports.</summary>
    /// <param name="host">host.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="databaseSchema">database Schema.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="environment">environment.</param>
    /// <param name="configureRoutes">configure Routes.</param>
    /// <param name="handlerAssemblies">handler Assemblies.</param>
    /// <returns>Operation result.</returns>
    public static IHostBuilder AddPlatformMessaging(
        this IHostBuilder host,
        string serviceName,
        string databaseSchema,
        IConfiguration configuration,
        IHostEnvironment environment,
        Action<KernelMessagingRouteBuilder> configureRoutes,
        params Assembly[] handlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseSchema);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(configureRoutes);

        var transportOptions = new BrokerTransportOptions();
        configuration.GetSection(BrokerTransportOptions.SectionName).Bind(transportOptions);

        var isTestEnv = KernelTestAuthMarker.IsTestEnvironment(environment);
        var rabbitCs = configuration.GetConnectionString("RabbitMq");
        var isLocalProvider = string.Equals(transportOptions.Provider, BrokerTransportOptions.ProviderLocal, StringComparison.OrdinalIgnoreCase);

        if (!isLocalProvider && string.IsNullOrWhiteSpace(rabbitCs) && !isTestEnv)
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:RabbitMq (or Messaging:Transport:Provider=Local) is required for service '{serviceName}' outside automated test environments.");
        }

        IMessageTransportAdapter transportAdapter = isLocalProvider
            ? new LocalInMemoryDatabaseTransportAdapter()
            : new RabbitMqTransportAdapter();

        var isExternalBrokerActive = isLocalProvider || !string.IsNullOrWhiteSpace(rabbitCs);
        var subscribedSet = new KernelSubscribedMessageSet();
        var boundMessagingOptions = new KernelMessagingOptions();
        configuration.GetSection(KernelMessagingOptions.SectionName).Bind(boundMessagingOptions);

        host.ConfigureServices((_, services) =>
        {
            services.AddOptions<BrokerTransportOptions>()
                .Bind(configuration.GetSection(BrokerTransportOptions.SectionName));
            services.TryAddSingleton(transportAdapter);

            services.TryAddSingleton<DucDang.Platform.Messaging.Deduplication.IBoundedEventDeduplicator>(_ =>
                new DucDang.Platform.Messaging.Deduplication.BoundedEventDeduplicator());
            services.AddKeyedSingleton<DucDang.Platform.Messaging.Deduplication.IBoundedEventDeduplicator>(
                serviceName,
                (_, _) => new DucDang.Platform.Messaging.Deduplication.BoundedEventDeduplicator());

            services.TryAddSingleton<IRuntimeInvalidationReconnectCoordinator, RuntimeInvalidationReconnectCoordinator>();

            services.TryAddSingleton<DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort>(sp =>
            {
                if (string.Equals(transportOptions.BroadcastMode, BrokerTransportOptions.BroadcastModeRedisPubSub, StringComparison.OrdinalIgnoreCase))
                {
                    return new RedisPubSubBroadcastInvalidationPort(
                        sp.GetService<IConnectionMultiplexer>(),
                        sp.GetService<IRuntimeInvalidationReconnectCoordinator>(),
                        sp.GetService<ILogger<RedisPubSubBroadcastInvalidationPort>>());
                }

                return !isLocalProvider && !string.IsNullOrWhiteSpace(rabbitCs)
                    ? new RabbitMqEphemeralFanoutBroadcastPort(configuration, sp.GetService<ILogger<RabbitMqEphemeralFanoutBroadcastPort>>())
                    : new LocalBroadcastInvalidationPort();
            });

            services.AddHostedService(sp => new WolverineStorageStartupCoordinator(
                sp.GetRequiredService<IWolverineRuntime>(),
                sp.GetRequiredService<IMessageTransportAdapter>(),
                configuration,
                environment,
                sp.GetRequiredService<IOptions<PlatformHostOptions>>(),
                sp.GetRequiredService<ILoggerFactory>()));
            services.PostConfigure<PlatformHostOptions>(hostOpts =>
            {
                if (string.IsNullOrWhiteSpace(hostOpts.DatabaseSchema))
                {
                    hostOpts.DatabaseSchema = databaseSchema;
                }
            });
            services.AddOptions<KernelMessagingOptions>()
                .Bind(configuration.GetSection(KernelMessagingOptions.SectionName))
                .ValidateOnStart();
            services.TryAddSingleton<IValidateOptions<KernelMessagingOptions>, KernelMessagingOptionsValidator>();
            services.TryAddSingleton<IKernelHostCliRunner, JasperFxHostCliRunner>();
            services.AddSingleton(subscribedSet);
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IMissingHandler, KernelMissingHandler>());
            services.AddScoped<IEventBus, WolverineEventBus>();
            services.TryAddScoped<IEfCoreTransactionalOutbox, WolverineEfCoreTransactionalOutbox>();
            services.AddHostedService<EnvelopeRetentionCleanupWorker>();
            services.AddHostedService<MessagingDlqMetricsWorker>();
            services.AddHostedService(sp => new BroadcastInvalidationSubscriptionWorker<IRuntimeInvalidationEvent>(
                sp.GetRequiredService<DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort>(),
                sp.GetRequiredService<IServiceScopeFactory>(),
                serviceName,
                sp.GetRequiredService<ILogger<BroadcastInvalidationSubscriptionWorker<IRuntimeInvalidationEvent>>>()));

            if (!isLocalProvider && !string.IsNullOrWhiteSpace(rabbitCs))
            {
                services.AddHostedService<RabbitMqRuntimeInvalidationReconnectWorker>();
            }
        });

        return host.UseWolverine(opts =>
        {
            opts.ConfigurePlatform(boundMessagingOptions, serviceName, handlerAssemblies);
            opts.Policies.Add(new AutoRegisterSubscribedEventsPolicy(subscribedSet));
            opts.AutoBuildMessageStorageOnStartup = AutoCreate.None;
            opts.ServiceName = serviceName;

            if (isTestEnv && string.Equals(configuration["Messaging:FastDurabilityPolling"], "true", StringComparison.OrdinalIgnoreCase))
            {
                opts.Durability.ScheduledJobFirstExecution = TimeSpan.FromMilliseconds(200);
                opts.Durability.ScheduledJobPollingTime = TimeSpan.FromMilliseconds(250);
                opts.Durability.NodeReassignmentPollingTime = TimeSpan.FromSeconds(1);
            }
            else if (!isTestEnv)
            {
                opts.Durability.ScheduledJobFirstExecution = TimeSpan.FromSeconds(1);
                opts.Durability.ScheduledJobPollingTime = TimeSpan.FromSeconds(1);
            }

            if (isExternalBrokerActive)
            {
                transportAdapter.ConfigureTransport(
                    opts,
                    transportOptions,
                    PlatformTopologyRegistry.Current.LogicalEvents,
                    serviceName,
                    configuration);
            }

            var routeBuilder = new KernelMessagingRouteBuilder(
                opts,
                serviceName,
                databaseSchema,
                configuration,
                transportAdapter,
                isExternalBrokerActive,
                subscribedSet);
            configureRoutes(routeBuilder);
        });
    }

    private sealed class AsyncConsumerValidationExceptionPolicy : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            foreach (var chain in chains)
            {
                if (typeof(IIntegrationEvent).IsAssignableFrom(chain.MessageType))
                {
                    chain.OnException<global::FluentValidation.ValidationException>().MoveToErrorQueue();
                }
            }
        }
    }

    private sealed class AutoRegisterSubscribedEventsPolicy(KernelSubscribedMessageSet subscribedSet) : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            foreach (var chain in chains)
            {
                if (typeof(IIntegrationEvent).IsAssignableFrom(chain.MessageType))
                {
                    subscribedSet.Types.Add(chain.MessageType);
                }
            }
        }
    }

    private sealed class JasperFxHostCliRunner : IKernelHostCliRunner
    {
        public Task<int> RunAsync(Microsoft.AspNetCore.Builder.WebApplication app, string[] args) =>
            app.RunJasperFxCommands(args);
    }

    private sealed class WolverineStorageStartupCoordinator(
        IWolverineRuntime runtime,
        IMessageTransportAdapter transportAdapter,
        IConfiguration configuration,
        IHostEnvironment environment,
        IOptions<PlatformHostOptions> hostOptions,
        ILoggerFactory loggerFactory) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            var defaultCs = configuration.GetConnectionString("DefaultConnection");
            var isPostgresRuntime = !string.IsNullOrWhiteSpace(defaultCs)
                && !defaultCs.Contains("DataSource=", StringComparison.OrdinalIgnoreCase);

            if (isPostgresRuntime && runtime.Storage is not IMessageDatabase)
            {
                throw new InvalidOperationException(
                    $"Service '{hostOptions.Value.ServiceName}' configures PostgreSQL 'ConnectionStrings:DefaultConnection' without durable Wolverine PostgreSQL storage. Call routes.UsePostgresqlEfCoreDurability() inside AddPlatformMessaging so transactional outbox guarantees are active.");
            }

            if (runtime.Storage is IMessageDatabase
                && KernelDatabaseMigrationRunner.ShouldRunStartupMigrations(configuration, environment))
            {
                var migrationCs = configuration["Database:MigrationConnectionString"];
                if (!string.IsNullOrWhiteSpace(migrationCs)
                    && !migrationCs.Contains("DataSource=", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(hostOptions.Value.DatabaseSchema))
                {
                    var migOpts = new WolverineOptions
                    {
                        ServiceName = runtime.Options.ServiceName,
                        AutoBuildMessageStorageOnStartup = AutoCreate.None
                    };
                    migOpts.PersistMessagesWithPostgresql(migrationCs, hostOptions.Value.DatabaseSchema);
                    migOpts.Services.AddSingleton(runtime);
                    migOpts.Services.AddSingleton(loggerFactory);
                    migOpts.Services.AddLogging();
                    migOpts.Services.AddSingleton(runtime.Options.Durability);

                    await using var sp = migOpts.Services.BuildServiceProvider();
                    var migStore = sp.GetRequiredService<IMessageStore>();
                    await migStore.Admin.MigrateAsync(AutoCreate.CreateOrUpdate).ConfigureAwait(false);
                }
            }

            await transportAdapter.PreDeclareTopologyAsync(
                PlatformTopologyRegistry.Current.LogicalEvents,
                configuration,
                cancellationToken).ConfigureAwait(false);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
