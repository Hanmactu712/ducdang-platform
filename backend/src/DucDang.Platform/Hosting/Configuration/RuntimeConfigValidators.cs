using System.Net;
using System.Net.Sockets;
using DucDang.Platform.Hosting.Http;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Validation outcome returned by <see cref="RuntimeConfigValidators"/>.
/// </summary>
public sealed record RuntimeConfigValidationResult(bool IsValid, string? ErrorMessage = null)
{
    /// <summary>Success.</summary>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult Success() => new(true, null);
    /// <summary>Failure.</summary>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult Failure(string message) => new(false, message);
}

/// <summary>
/// Platform-generic security validators for runtime non-secret configuration fields:
/// SSRF-hardened HTTPS/origin validation and public DNS hostname validation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class RuntimeConfigValidators
{
    private static readonly string[] s_blockedLocalSuffixes =
    [
        ".local",
        ".localhost",
        ".internal",
        ".arpa"
    ];

    /// <summary>Validate Non Empty String.</summary>
    /// <param name="value">value.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult ValidateNonEmptyString(string? value, string fieldKey) =>
        string.IsNullOrWhiteSpace(value)
            ? RuntimeConfigValidationResult.Failure($"Field '{fieldKey}' must not be empty.")
            : RuntimeConfigValidationResult.Success();

    /// <summary>Validate Allowed Origin.</summary>
    /// <param name="origin">origin.</param>
    /// <param name="isProduction">is Production.</param>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult ValidateAllowedOrigin(string? origin, bool isProduction)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return RuntimeConfigValidationResult.Failure("Origin must not be empty.");
        }

        var trimmed = origin.Trim();
        if (trimmed.EndsWith('/'))
        {
            return RuntimeConfigValidationResult.Failure("CORS origin must not include a trailing slash or path.");
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return RuntimeConfigValidationResult.Failure("Origin is not a valid absolute URI.");
        }

        if (!string.Equals(uri.PathAndQuery, "/", StringComparison.Ordinal)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return RuntimeConfigValidationResult.Failure("CORS origin must consist solely of scheme, host, and optional port without path, query, or fragment.");
        }

        return ValidateUrlCore(trimmed, allowLocalhostLoopback: !isProduction);
    }

    /// <summary>Validate Https Public Url.</summary>
    /// <param name="url">url.</param>
    /// <param name="allowLocalhostLoopback">allow Localhost Loopback.</param>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult ValidateHttpsPublicUrl(string? url, bool allowLocalhostLoopback) =>
        ValidateUrlCore(url, allowLocalhostLoopback);

    /// <summary>Validate Public Dns Hostname.</summary>
    /// <param name="host">host.</param>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigValidationResult ValidatePublicDnsHostname(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return RuntimeConfigValidationResult.Failure("Hostname must not be empty.");
        }

        var trimmed = host.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal)
            || trimmed.Contains('/', StringComparison.Ordinal)
            || trimmed.Contains(':', StringComparison.Ordinal)
            || trimmed.Contains('@', StringComparison.Ordinal)
            || trimmed.Contains('*', StringComparison.Ordinal)
            || trimmed.Any(char.IsWhiteSpace))
        {
            return RuntimeConfigValidationResult.Failure("Hostname must be a bare DNS hostname without scheme, port, credentials, wildcards, or path.");
        }

        if (IPAddress.TryParse(trimmed.Trim('[', ']'), out _))
        {
            return RuntimeConfigValidationResult.Failure("IP address literals are not permitted where a public DNS hostname is required.");
        }

        if (Uri.CheckHostName(trimmed) != UriHostNameType.Dns)
        {
            return RuntimeConfigValidationResult.Failure("Host is not a valid DNS hostname.");
        }

        if (IsReservedOrLocalHostname(trimmed))
        {
            return RuntimeConfigValidationResult.Failure("Loopback, single-label, and local/internal DNS suffixes are not permitted.");
        }

        if (trimmed.Split('.').Any(label => label.Length == 0))
        {
            return RuntimeConfigValidationResult.Failure("Hostname contains an empty label.");
        }

        return RuntimeConfigValidationResult.Success();
    }

    private static RuntimeConfigValidationResult ValidateUrlCore(string? url, bool allowLocalhostLoopback)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return RuntimeConfigValidationResult.Failure("URL must not be empty.");
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return RuntimeConfigValidationResult.Failure("Value is not a valid absolute URI.");
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return RuntimeConfigValidationResult.Failure("Userinfo credentials are not permitted in runtime configuration URIs.");
        }

        var host = uri.IdnHost;
        if (string.IsNullOrWhiteSpace(host))
        {
            return RuntimeConfigValidationResult.Failure("URI must specify a valid host.");
        }

        var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var isHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
        if (!isHttps && !isHttp)
        {
            return RuntimeConfigValidationResult.Failure("Only HTTPS (or non-production localhost HTTP) URIs are permitted.");
        }

        var hostUnbracketed = host.Trim('[', ']');
        if (IPAddress.TryParse(hostUnbracketed, out var ip))
        {
            // Reject IPv6-mapped IPv4 literals even for loopback (prevents ::ffff:127.0.0.1 bypasses).
            if (ip.IsIPv4MappedToIPv6)
            {
                return RuntimeConfigValidationResult.Failure("IPv6-mapped IPv4 address literals are not permitted.");
            }

            if (IPAddress.IsLoopback(ip))
            {
                return allowLocalhostLoopback
                    ? RuntimeConfigValidationResult.Success()
                    : RuntimeConfigValidationResult.Failure("Loopback IP targets are blocked in this environment.");
            }

            if (IsPrivateOrReservedAddress(ip))
            {
                return RuntimeConfigValidationResult.Failure("Private, link-local, metadata, or reserved IP addresses are not permitted.");
            }

            return isHttps
                ? RuntimeConfigValidationResult.Success()
                : RuntimeConfigValidationResult.Failure("Non-loopback origins must use HTTPS.");
        }

        if (string.Equals(hostUnbracketed, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return allowLocalhostLoopback
                ? RuntimeConfigValidationResult.Success()
                : RuntimeConfigValidationResult.Failure("Localhost URLs are blocked in Production.");
        }

        if (!isHttps)
        {
            return RuntimeConfigValidationResult.Failure("Public URLs must use HTTPS.");
        }

        if (IsReservedOrLocalHostname(hostUnbracketed))
        {
            return RuntimeConfigValidationResult.Failure("Local, single-label, and internal DNS suffixes are not permitted.");
        }

        return RuntimeConfigValidationResult.Success();
    }

    private static bool IsReservedOrLocalHostname(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || !host.Contains('.', StringComparison.Ordinal))
        {
            return true;
        }

        return s_blockedLocalSuffixes.Any(suffix =>
            host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPrivateOrReservedAddress(IPAddress ip) =>
        OutboundEgressValidator.IsBlockedIpAddress(ip);
}
