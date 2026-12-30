namespace DucDang.Platform.Primitives.Application.Messaging;

/// <summary>
/// Pluggable application-supplied topology catalog allowing <c>DucDang.Platform.Messaging</c> to remain
/// completely free of application-specific contract assemblies (application contract assemblies).
/// </summary>
/// <remarks>
/// Thread safety: <see cref="PlatformTopologyRegistry.Current"/> is atomically swapped at host startup before listeners bind.
/// </remarks>
public interface IPlatformTopologyCatalog
{
    /// <summary>Template string identifying per-service runtime invalidation topics (e.g. <c>{service}.runtime-invalidated</c>).</summary>
    string RuntimeInvalidationTopicPattern { get; }

    /// <summary>All registered logical event channel descriptors.</summary>
    IReadOnlyCollection<LogicalChannelDescriptor> LogicalEvents { get; }

    /// <summary>Resolves the runtime invalidation topic for a specific service.</summary>
    /// <param name="serviceName">Service identifier.</param>
    /// <returns>Concrete logical topic name.</returns>
    string GetRuntimeInvalidationTopic(string serviceName);

    /// <summary>Resolves the durable queue name for a consuming service and logical topic.</summary>
    /// <param name="serviceName">Consuming service identifier.</param>
    /// <param name="topicName">Logical topic name.</param>
    /// <returns>Concrete queue name.</returns>
    string GetDurableQueueName(string serviceName, string topicName);

    /// <summary>Looks up a logical channel descriptor by CLR event type.</summary>
    /// <param name="eventType">Integration event CLR type.</param>
    /// <param name="descriptor">Matching descriptor when found.</param>
    /// <returns><see langword="true"/> when registered; otherwise <see langword="false"/>.</returns>
    bool TryGetLogicalChannel(Type eventType, out LogicalChannelDescriptor? descriptor);

    /// <summary>Looks up a logical channel descriptor by Wolverine/wire message type name.</summary>
    /// <param name="messageType">Wire message type string.</param>
    /// <param name="descriptor">Matching descriptor when found.</param>
    /// <returns><see langword="true"/> when registered; otherwise <see langword="false"/>.</returns>
    bool TryGetLogicalChannelByMessageType(string? messageType, out LogicalChannelDescriptor? descriptor);

    /// <summary>Returns <see langword="true"/> when <paramref name="messageType"/> belongs to the catalog.</summary>
    /// <param name="messageType">Wire message type string.</param>
    /// <returns>True if known.</returns>
    bool IsKnownCatalogMessageType(string? messageType);

    /// <summary>Optional runtime invalidation integration event CLR type registered by the application.</summary>
    Type? RuntimeInvalidationEventType => null;
}

/// <summary>
/// Default empty topology catalog used until an application registers its catalog at host startup.
/// </summary>
public sealed class EmptyPlatformTopologyCatalog : IPlatformTopologyCatalog
{
    /// <summary>Singleton empty catalog instance.</summary>
    public static readonly EmptyPlatformTopologyCatalog Instance = new();

    /// <inheritdoc />
    public string RuntimeInvalidationTopicPattern => "{service}.runtime-invalidated";

    /// <inheritdoc />
    public IReadOnlyCollection<LogicalChannelDescriptor> LogicalEvents => [];

    /// <inheritdoc />
    public string GetRuntimeInvalidationTopic(string serviceName) =>
        $"{serviceName.Trim().ToLowerInvariant()}.runtime-invalidated";

    /// <inheritdoc />
    public string GetDurableQueueName(string serviceName, string topicName) =>
        $"{serviceName.Trim().ToLowerInvariant()}.{topicName.Trim().ToLowerInvariant()}";

    /// <inheritdoc />
    public bool TryGetLogicalChannel(Type eventType, out LogicalChannelDescriptor? descriptor)
    {
        descriptor = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetLogicalChannelByMessageType(string? messageType, out LogicalChannelDescriptor? descriptor)
    {
        descriptor = null;
        return false;
    }

    /// <inheritdoc />
    public bool IsKnownCatalogMessageType(string? messageType) => false;
}

/// <summary>
/// Process-wide holder for the active <see cref="IPlatformTopologyCatalog"/> supplied by the host application.
/// </summary>
public static class PlatformTopologyRegistry
{
    private static volatile IPlatformTopologyCatalog s_current = EmptyPlatformTopologyCatalog.Instance;

    /// <summary>Gets or sets the active application topology catalog.</summary>
    public static IPlatformTopologyCatalog Current
    {
        get => s_current;
        set => s_current = value ?? EmptyPlatformTopologyCatalog.Instance;
    }
}
