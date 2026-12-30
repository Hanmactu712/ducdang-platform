using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Primitives.Common.Security;

/// <summary>
/// Pure-BCL canonical user identifier masking utility preventing unmasked personal data persistence or logging.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class CanonicalUserIdentifierMasker
{
    /// <summary>Prefix used for pseudonymous fallback labels.</summary>
    public const string FallbackPrefix = "usr_***";

    /// <summary>Masked placeholder emitted for malformed email addresses.</summary>
    public const string MalformedMask = "***@***";

    private const string MaskStars = "***";

    /// <summary>Returns the deterministic pseudonymous fallback display label <c>usr_***&lt;last4Hex&gt;</c>.</summary>
    /// <param name="userId">Opaque user identifier.</param>
    /// <returns>Masked display label.</returns>
    public static string FallbackForUser(Guid userId)
    {
        var hex = userId.ToString("N");
        return $"{FallbackPrefix}{hex[^4..]}";
    }

    /// <summary>Formats a raw email into non-reversible masked form, or <see langword="null"/> when empty.</summary>
    /// <param name="rawEmail">Candidate raw email address.</param>
    /// <returns>Masked email string, <see cref="MalformedMask"/>, or <see langword="null"/>.</returns>
    public static string? MaskEmailOrNull(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return null;
        }

        var trimmed = rawEmail.Trim();
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex != trimmed.LastIndexOf('@') || atIndex == trimmed.Length - 1)
        {
            return MalformedMask;
        }

        var local = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];
        var dotIndex = domain.LastIndexOf('.');
        if (dotIndex <= 0 || dotIndex == domain.Length - 1)
        {
            return MalformedMask;
        }

        var tld = domain[(dotIndex + 1)..];
        if (string.IsNullOrWhiteSpace(tld))
        {
            return MalformedMask;
        }

        return $"{local[0]}{MaskStars}@{domain[0]}{MaskStars}.{tld}";
    }

    /// <summary>Formats a raw email into masked form, falling back to <see cref="FallbackForUser"/>.</summary>
    /// <param name="rawEmail">Candidate raw email address.</param>
    /// <param name="fallbackUserId">User GUID used when email is missing.</param>
    /// <returns>Non-reversible masked label.</returns>
    public static string MaskEmail(string? rawEmail, Guid fallbackUserId) =>
        MaskEmailOrNull(rawEmail) ?? FallbackForUser(fallbackUserId);
}

/// <summary>
/// Deterministic identity resolver translating arbitrary Firebase UIDs into canonical domain GUIDs.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class FirebaseIdentityResolver
{
    /// <summary>Canonical RFC 4122 UUIDv5 namespace for deterministic Firebase UID mapping.</summary>
    public static readonly Guid CanonicalNamespace = Guid.Parse("e1f9b310-7b56-4c8d-8a21-9e7f41a8c0d1");

    /// <summary>Resolves a domain <see cref="Guid"/> from a Firebase UID (parsing GUIDs directly or deriving UUIDv5).</summary>
    /// <param name="firebaseUid">Non-empty Firebase UID string.</param>
    /// <returns>Deterministic domain user GUID.</returns>
    public static Guid ResolveUserId(string firebaseUid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firebaseUid);
        return Guid.TryParse(firebaseUid, out var directGuid)
            ? directGuid
            : DeterministicGuid.Create(CanonicalNamespace, firebaseUid);
    }

    /// <summary>Extracts normalized <see cref="FirebaseClaims"/> from a verified <see cref="ClaimsPrincipal"/>.</summary>
    /// <param name="principal">Authenticated claims principal.</param>
    /// <returns>Normalized claim record.</returns>
    public static FirebaseClaims ExtractClaims(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var firebaseUid = principal.FindFirst("user_id")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value
            ?? string.Empty;

        Guid userId;
        if (Guid.TryParse(firebaseUid, out var uidGuid))
        {
            userId = uidGuid;
        }
        else if (Guid.TryParse(principal.FindFirst("guid")?.Value, out var customGuid))
        {
            userId = customGuid;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(firebaseUid))
            {
                throw new ArgumentException("Authenticated principal lacks a valid user identifier claim.", nameof(principal));
            }

            userId = ResolveUserId(firebaseUid);
        }

        var email = principal.FindFirst(ClaimTypes.Email)?.Value ?? principal.FindFirst("email")?.Value;
        var isAnonymous = CheckIsAnonymous(principal);
        var emailVerified = !isAnonymous && bool.TryParse(principal.FindFirst("email_verified")?.Value, out var ev) && ev;

        return new FirebaseClaims(userId, firebaseUid, email, isAnonymous, emailVerified);
    }

    private static bool CheckIsAnonymous(ClaimsPrincipal principal)
    {
        if (string.Equals(principal.FindFirst("provider_id")?.Value, "anonymous", StringComparison.OrdinalIgnoreCase)
            || string.Equals(principal.FindFirst("sign_in_provider")?.Value, "anonymous", StringComparison.OrdinalIgnoreCase)
            || string.Equals(principal.FindFirst("firebase:sign_in_provider")?.Value, "anonymous", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var firebaseClaim = principal.FindFirst("firebase")?.Value;
        if (!string.IsNullOrEmpty(firebaseClaim))
        {
            try
            {
                using var doc = JsonDocument.Parse(firebaseClaim);
                if (doc.RootElement.TryGetProperty("sign_in_provider", out var elem)
                    && string.Equals(elem.GetString(), "anonymous", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch (JsonException)
            {
                if (firebaseClaim.Contains("\"sign_in_provider\":\"anonymous\"", StringComparison.OrdinalIgnoreCase)
                    || firebaseClaim.Contains("\"sign_in_provider\": \"anonymous\"", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}

/// <summary>
/// Controls strictness and allow-list sourcing for outbound HTTP SSRF egress validation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum OutboundEgressProfile
{
    /// <summary>Strict allow-list for user-supplied attachment URLs.</summary>
    UserAttachment = 1,

    /// <summary>Allow-list for external AI/media provider origins and downloads.</summary>
    MediaProvider = 2
}

/// <summary>
/// Exception thrown when an outbound URL or resolved IP address violates SSRF/egress policies.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EgressValidationException : Exception
{
    /// <summary>Machine-readable error code describing the egress violation.</summary>
    public string ErrorCode { get; }

    /// <summary>Initializes a new egress validation exception.</summary>
    /// <param name="errorCode">Stable machine-readable error code.</param>
    /// <param name="message">Safe diagnostic message.</param>
    public EgressValidationException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

/// <summary>
/// Validated outbound target URI paired with its pinned public IP addresses.
/// </summary>
/// <param name="Uri">Validated target URI.</param>
/// <param name="Host">Normalized target host.</param>
/// <param name="Port">Target TCP port.</param>
/// <param name="PinnedAddresses">Public IP addresses pinned for connection.</param>
/// <param name="IsProviderOrigin">True when matching the configured provider origin.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record ValidatedEgressTarget(
    Uri Uri,
    string Host,
    int Port,
    IReadOnlyList<IPAddress> PinnedAddresses,
    bool IsProviderOrigin);

/// <summary>
/// Outbound SSRF allow-list validator and DNS-pinning socket connector (Constitution VI.4).
/// </summary>
/// <remarks>
/// Blocks loopback, private, link-local, CGNAT, metadata, and IPv6-mapped private CIDRs to defeat DNS rebinding.
/// </remarks>
public interface IOutboundEgressValidator
{
    /// <summary>Validates <paramref name="uri"/> and resolves + pins all returned IP addresses.</summary>
    /// <param name="uri">Candidate outbound URI.</param>
    /// <param name="profile">Validation profile.</param>
    /// <param name="providerBaseUri">Optional trusted provider base URI.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Validated target containing pinned public IPs.</returns>
    Task<ValidatedEgressTarget> ValidateUriAsync(
        Uri uri,
        OutboundEgressProfile profile,
        Uri? providerBaseUri = null,
        CancellationToken ct = default);

    /// <summary>Resolves and pins a single validated public IP address for <paramref name="host"/>.</summary>
    /// <param name="host">Target DNS hostname or literal IP.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Validated public <see cref="IPAddress"/>.</returns>
    Task<IPAddress> ResolveAndPinAddressAsync(string host, CancellationToken ct = default);

    /// <summary>Creates a pinned <see cref="SocketsHttpHandler.ConnectCallback"/> preventing DNS rebinding.</summary>
    /// <param name="profile">Validation profile.</param>
    /// <param name="providerBaseUri">Optional trusted provider base URI.</param>
    /// <returns>Socket connect callback delegate.</returns>
    Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> CreatePinnedConnectCallback(
        OutboundEgressProfile profile,
        Uri? providerBaseUri = null);
}

/// <summary>
/// Pure-BCL unified catalog of secret, credential, header, query parameter, and PII redaction rules.
/// </summary>
/// <remarks>
/// Used uniformly across Serilog enrichers, OpenTelemetry activity processors, and outbound LLM captures (Constitution VI.5, VII).
/// </remarks>
public static partial class KernelRedactionCatalog
{
    /// <summary>Replacement token for redacted values.</summary>
    public const string RedactedValue = "[REDACTED]";

    /// <summary>Suffix appended when redacted text exceeds a caller character cap.</summary>
    public const string TruncationMarker = "... [TRUNCATED]";

    private const int RegexTimeoutMs = 500;

    private static readonly HashSet<string> s_sensitiveHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Proxy-Authorization", "Cookie", "Set-Cookie", "X-Api-Key", "X-Auth-Token",
        "X-Internal-Token", "X-Webhook-Secret", "X-Webhook-Signature", "Stripe-Signature",
        "Paddle-Signature", "X-Signature", "X-Csrf-Token", "X-Xsrf-Token", "X-EInvoice-Signature"
    };

    private static readonly HashSet<string> s_sensitiveQueryParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "token", "access_token", "sig", "code", "secret", "key", "message", "q"
    };

    private static readonly HashSet<string> s_preservedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "PromptTokens", "CompletionTokens", "CachedTokens", "InputTokens", "OutputTokens",
        "TotalTokens", "IdempotencyKey", "CacheKey", "RouteKey", "StorageKey", "LogicalKey"
    };

    private static readonly string[] s_credentialPropertySubstrings =
    [
        "Secret", "Password", "ConnectionString", "Email", "Phone", "AccessToken", "RefreshToken",
        "IdToken", "AuthToken", "Bearer", "DeviceToken", "PushToken", "UnsubscribeToken",
        "ApiKey", "SecretKey", "PrivateKey", "SigningKey", "EncryptionKey", "ChecksumKey",
        "ProtectionKey", "AccessKey", "MasterKey", "BuyerName", "BuyerPersonalIdOrTaxCode", "BuyerAddress"
    ];

    /// <summary>Case-insensitive set of HTTP headers redacted in logs and traces.</summary>
    public static IReadOnlySet<string> SensitiveHeaderNames => s_sensitiveHeaders;

    /// <summary>Case-insensitive set of query parameter names redacted in logs and traces.</summary>
    public static IReadOnlySet<string> SensitiveQueryParamNames => s_sensitiveQueryParams;

    /// <summary>Case-insensitive set of operational property names exempted from substring redaction.</summary>
    public static IReadOnlySet<string> PreservedOperationalProperties => s_preservedProperties;

    /// <summary>Substrings identifying credential or PII structured property names.</summary>
    public static IReadOnlyList<string> CredentialPropertySubstrings => s_credentialPropertySubstrings;

    [GeneratedRegex(@"Bearer\s+(?!\[REDACTED\])[a-zA-Z0-9_\-\.]+", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\bBearer\s+eyJ[a-zA-Z0-9_\-\.]+\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex BearerJwtRegex();

    [GeneratedRegex(@"\bsk-(?!\[REDACTED\])[a-zA-Z0-9_\-]+", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex SkKeyRegex();

    [GeneratedRegex(@"\bsk-[a-zA-Z0-9_\-]{20,}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex LongSkKeyRegex();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex AwsKeyRegex();

    [GeneratedRegex(@"\bgh[pousr]_[a-zA-Z0-9]{36,}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex GitHubTokenRegex();

    [GeneratedRegex(@"-----BEGIN (?:[A-Z ]+)?PRIVATE KEY-----", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"(?i)(?<prefix>[""']?\b[a-zA-Z0-9_.-]*(?:secret|token|password|passwd|pwd|api[_-]?key)[a-zA-Z0-9_.-]*[""']?\s*[:=]\s*[""']?)(?:(?!\[REDACTED\])[^""'\s,;{}]+)(?<suffix>[""']?)", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex KeyValueSecretRegex();

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd)\s*[:=]\s*\S+", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex PasswordAssignmentRegex();

    [GeneratedRegex(@"\b(?:\d[ -]*?){13,19}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex CardCandidateRegex();

    [GeneratedRegex(@"\b\d{3}-\d{2}-\d{4}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex SsnRegex();

    [GeneratedRegex(@"(?<![A-Za-z0-9._%+\-*])(?![A-Za-z0-9]\*\*\*@[A-Za-z0-9]\*\*\*\.[A-Za-z]{2,})(?!\*\*\*@\*\*\*)(?>[A-Za-z0-9._%+\-]+)@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled, RegexTimeoutMs)]
    private static partial Regex RawEmailRegex();

    /// <summary>Determines whether an HTTP header name is sensitive and must be redacted.</summary>
    /// <param name="headerName">Header name.</param>
    /// <returns><see langword="true"/> when sensitive.</returns>
    public static bool IsSensitiveHeader(string? headerName) =>
        !string.IsNullOrWhiteSpace(headerName) && s_sensitiveHeaders.Contains(headerName.Trim());

    /// <summary>Determines whether a URL query parameter name is sensitive and must be redacted.</summary>
    /// <param name="paramName">Query parameter name.</param>
    /// <returns><see langword="true"/> when sensitive.</returns>
    public static bool IsSensitiveQueryParam(string? paramName) =>
        !string.IsNullOrWhiteSpace(paramName) && s_sensitiveQueryParams.Contains(paramName.Trim());

    /// <summary>Determines whether a structured property name is explicitly preserved from redaction.</summary>
    /// <param name="propertyName">Property name.</param>
    /// <returns><see langword="true"/> when preserved.</returns>
    public static bool IsPreservedOperationalProperty(string? propertyName) =>
        !string.IsNullOrWhiteSpace(propertyName) && s_preservedProperties.Contains(propertyName.Trim());

    /// <summary>Determines whether a structured property name likely carries credentials or PII.</summary>
    /// <param name="propertyName">Property name.</param>
    /// <returns><see langword="true"/> when the value should be redacted.</returns>
    public static bool IsCredentialPropertyName(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName) || IsPreservedOperationalProperty(propertyName))
        {
            return false;
        }

        foreach (var substring in s_credentialPropertySubstrings)
        {
            if (propertyName.Contains(substring, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Scrubs tokens, keys, passwords, and raw email addresses from free-form text.</summary>
    /// <param name="text">Input text.</param>
    /// <param name="maxChars">Optional maximum output character length.</param>
    /// <returns>Redacted text.</returns>
    public static string RedactSecrets(string? text, int? maxChars = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (maxChars <= 0)
        {
            return TruncationMarker;
        }

        var result = BearerTokenRegex().Replace(text, $"Bearer {RedactedValue}");
        result = SkKeyRegex().Replace(result, RedactedValue);
        result = AwsKeyRegex().Replace(result, RedactedValue);
        result = GitHubTokenRegex().Replace(result, RedactedValue);
        result = KeyValueSecretRegex().Replace(result, $"${{prefix}}{RedactedValue}${{suffix}}");
        result = RawEmailRegex().Replace(result, RedactedValue);

        if (maxChars.HasValue && result.Length > maxChars.Value)
        {
            return string.Concat(result.AsSpan(0, maxChars.Value), TruncationMarker);
        }

        return result;
    }

    /// <summary>Detects Luhn-valid payment card sequences.</summary>
    /// <param name="content">Text to scan.</param>
    /// <returns><see langword="true"/> if a valid card number candidate is found.</returns>
    public static bool ContainsLuhnCardNumber(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        Span<char> digits = stackalloc char[20];
        foreach (Match match in CardCandidateRegex().Matches(content))
        {
            var digitCount = 0;
            var exceedsMaxDigits = false;
            foreach (var c in match.Value)
            {
                if (char.IsAsciiDigit(c))
                {
                    if (digitCount >= 19)
                    {
                        exceedsMaxDigits = true;
                        break;
                    }

                    digits[digitCount++] = c;
                }
            }

            if (!exceedsMaxDigits && digitCount is >= 13 and <= 19 && PassesLuhn(digits[..digitCount]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Detects high-confidence API key or PEM private key patterns.</summary>
    /// <param name="content">Text to scan.</param>
    /// <returns><see langword="true"/> if detected.</returns>
    public static bool ContainsApiKeyOrSecretShape(string? content) =>
        !string.IsNullOrWhiteSpace(content)
        && (LongSkKeyRegex().IsMatch(content)
            || AwsKeyRegex().IsMatch(content)
            || GitHubTokenRegex().IsMatch(content)
            || PrivateKeyRegex().IsMatch(content));

    /// <summary>Detects password assignments or bearer JWT strings.</summary>
    /// <param name="content">Text to scan.</param>
    /// <returns><see langword="true"/> if detected.</returns>
    public static bool ContainsPasswordOrBearerJwt(string? content) =>
        !string.IsNullOrWhiteSpace(content)
        && (PasswordAssignmentRegex().IsMatch(content) || BearerJwtRegex().IsMatch(content));

    /// <summary>Detects US SSN patterns.</summary>
    /// <param name="content">Text to scan.</param>
    /// <returns><see langword="true"/> if detected.</returns>
    public static bool ContainsSsn(string? content) =>
        !string.IsNullOrWhiteSpace(content) && SsnRegex().IsMatch(content);

    /// <summary>Runs all sensitive content detectors against <paramref name="content"/>.</summary>
    /// <param name="content">Text to scan.</param>
    /// <returns><see langword="true"/> when any sensitive pattern matches.</returns>
    public static bool ContainsSensitiveContent(string? content) =>
        ContainsLuhnCardNumber(content)
        || ContainsApiKeyOrSecretShape(content)
        || ContainsPasswordOrBearerJwt(content)
        || ContainsSsn(content);

    private static bool PassesLuhn(ReadOnlySpan<char> digits)
    {
        var sum = 0;
        var alternate = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var n = digits[i] - '0';
            if (alternate)
            {
                n *= 2;
                if (n > 9)
                {
                    n -= 9;
                }
            }

            sum += n;
            alternate = !alternate;
        }

        return sum % 10 == 0;
    }
}
