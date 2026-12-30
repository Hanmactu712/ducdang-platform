namespace DucDang.Platform.Messaging.Transports;

/// <summary>
/// RabbitMQ-specific topology auto-provision and pre-declaration options nested under <see cref="BrokerTransportOptions.RabbitMq"/>.
/// </summary>
/// <remarks>
/// Replaces hardcoded product username prefixes with explicit opt-in configuration under section
/// <c>Messaging:Transport:RabbitMq</c>.
/// </remarks>
public sealed class RabbitMqTransportOptions
{
    /// <summary>Configuration section path.</summary>
    public const string SectionName = "Messaging:Transport:RabbitMq";

    /// <summary>
    /// Optional explicit override controlling whether RabbitMQ <c>AutoProvision()</c> and startup exchange pre-declaration run.
    /// When <see langword="null"/>, auto-pre-declaration is skipped if the connection username matches <see cref="ScopedUsernamePrefixes"/>.
    /// </summary>
    public bool? AutoPreDeclareTopology { get; init; }

    /// <summary>
    /// Case-insensitive username prefixes treated as scoped runtime credentials that rely on pre-provisioned topology definitions.
    /// Empty by default.
    /// </summary>
    public IReadOnlyList<string> ScopedUsernamePrefixes { get; init; } = [];
}
