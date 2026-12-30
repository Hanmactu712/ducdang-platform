using System.Collections.Concurrent;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Validation;

/// <summary>
/// Pluggable runtime contract validator for integration events, routing missing required runtime fields
/// directly to DLQ with zero retries while keeping <c>DucDang.Platform.Messaging</c> free of application event assemblies.
/// </summary>
/// <remarks>
/// Applications register event-specific validators via <see cref="Register"/> at startup.
/// </remarks>
public static class EventPayloadRuntimeValidator
{
    private static readonly ConcurrentDictionary<Type, Action<IIntegrationEvent>> s_validators = new();

    /// <summary>Registers a typed runtime payload validator for <typeparamref name="TEvent"/>.</summary>
    /// <typeparam name="TEvent">Integration event CLR type.</typeparam>
    /// <param name="validator">Validation delegate throwing <see cref="InvalidIntegrationEventMetadataException"/> on invalid fields.</param>
    public static void Register<TEvent>(Action<TEvent> validator)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(validator);
        s_validators[typeof(TEvent)] = evt => validator((TEvent)evt);
    }

    /// <summary>Validates <paramref name="evt"/> using any registered typed validator.</summary>
    /// <param name="evt">Deserialized integration event instance.</param>
    public static void Validate(IIntegrationEvent evt)
    {
        ArgumentNullException.ThrowIfNull(evt);
        if (s_validators.TryGetValue(evt.GetType(), out var validator))
        {
            validator(evt);
        }
    }

    /// <summary>Ensures a numeric version/sequence field is strictly positive.</summary>
    /// <param name="value">Field value.</param>
    /// <param name="eventName">Event type name.</param>
    /// <param name="propertyName">Property name.</param>
    public static void RequirePositive(long? value, string eventName, string propertyName)
    {
        if (value is null or < 1)
        {
            throw new InvalidIntegrationEventMetadataException(
                $"{eventName}.{propertyName} must be >= 1.");
        }
    }

    /// <summary>Ensures a required string property is non-empty.</summary>
    /// <param name="value">Field value.</param>
    /// <param name="eventName">Event type name.</param>
    /// <param name="propertyName">Property name.</param>
    public static void RequireNonEmpty(string? value, string eventName, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidIntegrationEventMetadataException($"{eventName}.{propertyName} must not be empty.");
        }
    }

    /// <summary>Ensures chunk/batch indices satisfy <c>1 &lt;= index &lt;= total</c>.</summary>
    /// <param name="index">1-based index.</param>
    /// <param name="total">Total count.</param>
    /// <param name="eventName">Event type name.</param>
    /// <param name="indexName">Index property name.</param>
    /// <param name="totalName">Total property name.</param>
    public static void RequireRange(int index, int total, string eventName, string indexName, string totalName)
    {
        if (index < 1 || total < index)
        {
            throw new InvalidIntegrationEventMetadataException(
                $"{eventName}.{indexName} ({index}) and {totalName} ({total}) must satisfy 1 <= {indexName} <= {totalName}.");
        }
    }
}
