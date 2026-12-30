using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using DucDang.Platform.Primitives.Common.Security;
using Microsoft.AspNetCore.Http;
using Serilog.Core;
using Serilog.Events;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// Enriches Serilog log events with <c>ServiceName</c>, <c>Environment</c>, <c>CorrelationId</c>,
/// <c>TraceId</c>, and pseudonymous <c>UserId</c> (never raw emails or external UIDs).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformIdentityAndTraceEnricher : ILogEventEnricher
{
    private readonly string _serviceName;
    private readonly string _environmentName;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    /// <summary>Initializes the enricher with service metadata and optional HTTP context accessor.</summary>
    /// <param name="serviceName">Canonical service name.</param>
    /// <param name="environmentName">Hosting environment name.</param>
    /// <param name="httpContextAccessor">Optional HTTP context accessor.</param>
    public PlatformIdentityAndTraceEnricher(string serviceName, string environmentName, IHttpContextAccessor? httpContextAccessor = null)
    {
        _serviceName = serviceName;
        _environmentName = environmentName;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        ArgumentNullException.ThrowIfNull(propertyFactory);

        logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("ServiceName", _serviceName));
        logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("Environment", _environmentName));

        var correlationId = CorrelationContext.CurrentId
            ?? _httpContextAccessor?.HttpContext?.Items[CorrelationContext.ItemKey] as string;
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(CorrelationContext.ItemKey, correlationId));
        }

        if (Activity.Current is { } activity && activity.TraceId != default)
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("TraceId", activity.TraceId.ToString()));
        }

        if (_httpContextAccessor?.HttpContext?.User is { Identity.IsAuthenticated: true } principal)
        {
            try
            {
                var claims = FirebaseIdentityResolver.ExtractClaims(principal);
                if (claims.UserId != Guid.Empty)
                {
                    logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("UserId", claims.UserId));
                }
            }
            catch (ArgumentException)
            {
                // Principal lacked resolvable user claim; omit UserId safely.
            }
        }
    }
}

/// <summary>
/// Scrubs sensitive top-level and nested Serilog log properties matching <see cref="PlatformRedactionRules"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RedactingLogEventEnricher : ILogEventEnricher
{
    /// <inheritdoc />
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        ArgumentNullException.ThrowIfNull(propertyFactory);

        foreach (var key in logEvent.Properties.Keys.ToArray())
        {
            if (PlatformRedactionRules.ShouldRedactProperty(key))
            {
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(key, PlatformRedactionRules.RedactedValue));
                continue;
            }

            var value = logEvent.Properties[key];
            var redacted = RedactValue(value);
            if (!ReferenceEquals(redacted, value))
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(key, redacted));
            }
        }
    }

    private static LogEventPropertyValue RedactValue(LogEventPropertyValue propValue) =>
        propValue switch
        {
            StructureValue s => RedactStructure(s),
            DictionaryValue d => RedactDictionary(d),
            SequenceValue q => RedactSequence(q),
            _ => propValue
        };

    private static DictionaryValue RedactDictionary(DictionaryValue dict)
    {
        var changed = false;
        var updated = new List<KeyValuePair<ScalarValue, LogEventPropertyValue>>(dict.Elements.Count);
        foreach (var (k, v) in dict.Elements)
        {
            if (PlatformRedactionRules.ShouldRedactProperty(k.Value?.ToString()))
            {
                updated.Add(new KeyValuePair<ScalarValue, LogEventPropertyValue>(k, new ScalarValue(PlatformRedactionRules.RedactedValue)));
                changed = true;
            }
            else
            {
                var rv = RedactValue(v);
                if (!ReferenceEquals(rv, v))
                {
                    changed = true;
                }

                updated.Add(new KeyValuePair<ScalarValue, LogEventPropertyValue>(k, rv));
            }
        }

        return changed ? new DictionaryValue(updated) : dict;
    }

    private static SequenceValue RedactSequence(SequenceValue seq)
    {
        var changed = false;
        var updated = new List<LogEventPropertyValue>(seq.Elements.Count);
        foreach (var el in seq.Elements)
        {
            var re = RedactValue(el);
            if (!ReferenceEquals(re, el))
            {
                changed = true;
            }

            updated.Add(re);
        }

        return changed ? new SequenceValue(updated) : seq;
    }

    private static StructureValue RedactStructure(StructureValue structure)
    {
        var changed = false;
        var updated = new List<LogEventProperty>(structure.Properties.Count);
        foreach (var prop in structure.Properties)
        {
            if (PlatformRedactionRules.ShouldRedactProperty(prop.Name))
            {
                updated.Add(new LogEventProperty(prop.Name, new ScalarValue(PlatformRedactionRules.RedactedValue)));
                changed = true;
            }
            else
            {
                var rv = RedactValue(prop.Value);
                if (!ReferenceEquals(rv, prop.Value))
                {
                    changed = true;
                }

                updated.Add(new LogEventProperty(prop.Name, rv));
            }
        }

        return changed ? new StructureValue(updated, structure.TypeTag) : structure;
    }
}

/// <summary>
/// Serilog destructuring policy scrubbing sensitive credential properties on structured DTOs prior to serialization.
/// </summary>
/// <remarks>
/// Bounds recursion depth and refuses to call arbitrary <c>ToString()</c> on deep records to prevent secret leakage.
/// </remarks>
public sealed class RedactingDestructuringPolicy : IDestructuringPolicy
{
    private static readonly AsyncLocal<int> s_depth = new();
    private static readonly AsyncLocal<HashSet<object>?> s_visited = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> s_propertiesCache = new();
    private const int MaxDepth = 4;

    /// <inheritdoc />
    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        if (value is null || value is string || value.GetType().IsPrimitive || value.GetType().IsEnum ||
            value is Guid || value is DateTime || value is DateTimeOffset || value is TimeSpan || value is decimal)
        {
            result = null;
            return false;
        }

        if (value is System.Collections.IEnumerable and not System.Collections.IDictionary)
        {
            result = null;
            return false;
        }

        var visited = s_visited.Value;
        var ownsVisited = false;
        if (visited is null)
        {
            visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
            s_visited.Value = visited;
            ownsVisited = true;
        }

        if (!visited.Add(value))
        {
            result = new ScalarValue("[CIRCULAR]");
            return true;
        }

        if (s_depth.Value >= MaxDepth)
        {
            visited.Remove(value);
            if (ownsVisited)
            {
                s_visited.Value = null;
            }

            result = new ScalarValue(PlatformRedactionRules.RedactedValue);
            return true;
        }

        s_depth.Value++;
        try
        {
            if (value is System.Collections.IDictionary dict)
            {
                var elements = new List<KeyValuePair<ScalarValue, LogEventPropertyValue>>(dict.Count);
                foreach (System.Collections.DictionaryEntry entry in dict)
                {
                    var keyStr = entry.Key?.ToString() ?? string.Empty;
                    var scalarKey = new ScalarValue(keyStr);
                    elements.Add(PlatformRedactionRules.ShouldRedactProperty(keyStr)
                        ? new KeyValuePair<ScalarValue, LogEventPropertyValue>(scalarKey, new ScalarValue(PlatformRedactionRules.RedactedValue))
                        : new KeyValuePair<ScalarValue, LogEventPropertyValue>(scalarKey, propertyValueFactory.CreatePropertyValue(entry.Value, destructureObjects: true)));
                }

                result = new DictionaryValue(elements);
                return true;
            }

            var type = value.GetType();
            var props = s_propertiesCache.GetOrAdd(type, static t =>
                t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(static p => p.CanRead && p.GetIndexParameters().Length == 0)
                    .ToArray());

            if (!props.Any(static p => PlatformRedactionRules.ShouldRedactProperty(p.Name)))
            {
                result = null;
                return false;
            }

            var logProps = new List<LogEventProperty>(props.Length);
            foreach (var prop in props)
            {
                if (PlatformRedactionRules.ShouldRedactProperty(prop.Name))
                {
                    logProps.Add(new LogEventProperty(prop.Name, new ScalarValue(PlatformRedactionRules.RedactedValue)));
                    continue;
                }

                object? propVal;
                try
                {
                    propVal = prop.GetValue(value);
                }
                catch
                {
                    propVal = null;
                }

                logProps.Add(new LogEventProperty(prop.Name, propertyValueFactory.CreatePropertyValue(propVal, destructureObjects: true)));
            }

            result = new StructureValue(logProps, type.Name);
            return true;
        }
        finally
        {
            s_depth.Value--;
            visited.Remove(value);
            if (ownsVisited)
            {
                s_visited.Value = null;
            }
        }
    }
}
