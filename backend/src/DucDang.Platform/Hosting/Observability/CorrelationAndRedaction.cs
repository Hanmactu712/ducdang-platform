using System.Text.RegularExpressions;
using DucDang.Platform.Primitives.Common.Security;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// Ambient <see cref="AsyncLocal{T}"/> correlation context propagated across HTTP, outbound HTTP, messaging, and workers.
/// </summary>
/// <remarks>
/// Invalid or blank correlation identifiers are replaced with a newly generated 32-character hex GUID.
/// </remarks>
public static partial class CorrelationContext
{
    /// <summary>Canonical HTTP correlation ID header name.</summary>
    public const string HeaderName = "X-Correlation-Id";

    /// <summary>HTTP context item key and Serilog log property name.</summary>
    public const string ItemKey = "CorrelationId";

    /// <summary>Maximum allowed length of a correlation identifier.</summary>
    public const int MaxLength = 128;

    private static readonly AsyncLocal<string?> s_current = new();

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,128}$", RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex ValidIdPattern();

    /// <summary>Current ambient correlation identifier, or <see langword="null"/> when none is active.</summary>
    public static string? CurrentId => s_current.Value;

    /// <summary>Validates that <paramref name="correlationId"/> matches safe allow-listed characters and bounds.</summary>
    /// <param name="correlationId">Candidate correlation ID.</param>
    /// <returns><see langword="true"/> if valid; otherwise <see langword="false"/>.</returns>
    public static bool IsValid(string? correlationId) =>
        !string.IsNullOrWhiteSpace(correlationId)
        && correlationId.Length <= MaxLength
        && ValidIdPattern().IsMatch(correlationId);

    /// <summary>Returns <paramref name="candidate"/> when valid, or generates a fresh hex GUID.</summary>
    /// <param name="candidate">Candidate correlation ID.</param>
    /// <returns>Normalized safe correlation ID.</returns>
    public static string NormalizeOrCreate(string? candidate) =>
        IsValid(candidate) ? candidate! : Guid.NewGuid().ToString("N");

    /// <summary>Returns the current ambient correlation ID, or creates a fresh one.</summary>
    /// <returns>Non-empty correlation ID.</returns>
    public static string GetOrCreate() =>
        IsValid(s_current.Value) ? s_current.Value! : Guid.NewGuid().ToString("N");

    /// <summary>Activates a correlation scope restoring the previous ID on disposal.</summary>
    /// <param name="correlationId">Optional candidate correlation ID.</param>
    /// <returns>Disposable scope token.</returns>
    public static IDisposable BeginScope(string? correlationId = null)
    {
        var previous = s_current.Value;
        s_current.Value = NormalizeOrCreate(correlationId);
        return new Scope(previous);
    }

    private sealed class Scope(string? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            s_current.Value = previous;
            _disposed = true;
        }
    }
}

/// <summary>
/// Credential and PII redaction helpers delegating core patterns to <see cref="KernelRedactionCatalog"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static partial class PlatformRedactionRules
{
    /// <summary>Replacement placeholder inserted for redacted values.</summary>
    public const string RedactedValue = KernelRedactionCatalog.RedactedValue;

    [GeneratedRegex(@"(?i)\b(Bearer|Internal|Basic)\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled, matchTimeoutMilliseconds: 500)]
    private static partial Regex AuthSchemeTokenPattern();

    [GeneratedRegex(@"(?i)\b(api[_-]?key|secret|token|password|authorization|checksum)\s*[:=]\s*[""']?[^\s""',;]+", RegexOptions.Compiled, matchTimeoutMilliseconds: 500)]
    private static partial Regex KeyValueSecretPattern();

    /// <summary>Determines whether <paramref name="headerName"/> is sensitive.</summary>
    /// <param name="headerName">HTTP header name.</param>
    /// <returns><see langword="true"/> if sensitive.</returns>
    public static bool IsSensitiveHeader(string? headerName) => KernelRedactionCatalog.IsSensitiveHeader(headerName);

    /// <summary>Redacts sensitive HTTP header values while preserving safe headers.</summary>
    /// <param name="headerName">HTTP header name.</param>
    /// <param name="value">Original header value.</param>
    /// <returns>Redacted placeholder or original value.</returns>
    public static string RedactHeader(string headerName, string value) =>
        IsSensitiveHeader(headerName) ? RedactedValue : value;

    /// <summary>Redacts sensitive query string parameters while preserving non-sensitive parameters.</summary>
    /// <param name="queryString">Raw query string (with or without leading <c>?</c>).</param>
    /// <returns>Redacted query string.</returns>
    public static string RedactQueryString(string? queryString)
    {
        if (string.IsNullOrEmpty(queryString))
        {
            return string.Empty;
        }

        var hasLeadingQuestion = queryString.StartsWith('?');
        var trimmed = hasLeadingQuestion ? queryString[1..] : queryString;
        if (string.IsNullOrEmpty(trimmed))
        {
            return queryString;
        }

        var parts = trimmed.Split('&');
        for (var i = 0; i < parts.Length; i++)
        {
            var eqIdx = parts[i].IndexOf('=');
            if (eqIdx <= 0)
            {
                continue;
            }

            var paramName = Uri.UnescapeDataString(parts[i][..eqIdx]);
            if (KernelRedactionCatalog.IsSensitiveQueryParam(paramName))
            {
                parts[i] = $"{parts[i][..eqIdx]}={RedactedValue}";
            }
        }

        var joined = string.Join('&', parts);
        return hasLeadingQuestion ? "?" + joined : joined;
    }

    /// <summary>Determines whether a structured log or span property must be redacted.</summary>
    /// <param name="propertyName">Property or tag name.</param>
    /// <returns><see langword="true"/> when sensitive.</returns>
    public static bool ShouldRedactProperty(string? propertyName) =>
        KernelRedactionCatalog.IsCredentialPropertyName(propertyName);

    /// <summary>Redacts tokens, API keys, passwords, and raw emails inside free-form diagnostic text.</summary>
    /// <param name="text">Input diagnostic text.</param>
    /// <returns>Redacted text.</returns>
    public static string RedactText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var redacted = AuthSchemeTokenPattern().Replace(text, $"$1 {RedactedValue}");
        redacted = KeyValueSecretPattern().Replace(redacted, $"$1={RedactedValue}");
        return KernelRedactionCatalog.RedactSecrets(redacted);
    }
}
