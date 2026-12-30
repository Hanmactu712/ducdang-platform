using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using DucDang.Platform.Primitives.Common.Security;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Split outbound SSRF allow-list validator blocking loopback, private, link-local, CGNAT, metadata,
/// and IPv4-mapped IPv6 addresses with DNS pinning to prevent DNS rebinding (Constitution VI.4).
/// </summary>
/// <remarks>
/// Production/Staging environments strictly enforce <c>https://</c> on port <c>443</c>.
/// </remarks>
public sealed class OutboundEgressValidator : IOutboundEgressValidator
{
    /// <summary>Error code emitted when an outbound target violates egress policy.</summary>
    public const string UnsafeEgressTargetErrorCode = "UNSAFE_EGRESS_TARGET";

    /// <summary>Configuration key holding allowed user-attachment hostnames.</summary>
    public const string AttachmentAllowListKey = "AgentOrchestration:AttachmentHostAllowList";

    /// <summary>Configuration key holding allowed media-provider hostnames.</summary>
    public const string MediaAllowListKey = "LlmProvider:MediaHostAllowList";

    private static readonly TimeSpan s_pinTtl = TimeSpan.FromSeconds(60);

    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _dnsResolver;
    private readonly Func<IPEndPoint, CancellationToken, ValueTask<Stream>> _connectAsync;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, (IPAddress[] Addresses, DateTimeOffset ExpiresAtUtc)> _pinnedDns =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes the validator using system DNS resolution and TCP socket connections.</summary>
    /// <param name="environment">Hosting environment.</param>
    /// <param name="configuration">Application configuration root.</param>
    public OutboundEgressValidator(IHostEnvironment environment, IConfiguration configuration)
        : this(environment, configuration, dnsResolver: null, connectAsync: null, timeProvider: null)
    {
    }

    /// <summary>Initializes the validator with injectable DNS resolver, socket connector, and clock for deterministic testing.</summary>
    /// <param name="environment">Hosting environment.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="dnsResolver">Optional custom DNS resolver.</param>
    /// <param name="connectAsync">Optional custom socket connector.</param>
    /// <param name="timeProvider">Optional clock provider.</param>
    public OutboundEgressValidator(
        IHostEnvironment environment,
        IConfiguration configuration,
        Func<string, CancellationToken, Task<IPAddress[]>>? dnsResolver,
        Func<IPEndPoint, CancellationToken, ValueTask<Stream>>? connectAsync = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(configuration);
        _environment = environment;
        _configuration = configuration;
        _dnsResolver = dnsResolver ?? Dns.GetHostAddressesAsync;
        _connectAsync = connectAsync ?? ConnectSocketAsync;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ValidatedEgressTarget> ValidateUriAsync(
        Uri uri,
        OutboundEgressProfile profile,
        Uri? providerBaseUri = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, "Outbound URI must be absolute.");
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, "Userinfo credentials are forbidden in outbound URIs.");
        }

        var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var isHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
        if (!isHttps && !isHttp)
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"Unsupported scheme '{uri.Scheme}'.");
        }

        var isDevOrTest = IsDevOrTest(_environment);
        if (!isDevOrTest && (!isHttps || uri.Port != 443))
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, "Outbound egress requires https:// on port 443 outside Development/Test.");
        }

        var host = uri.IdnHost.Trim().Trim('[', ']').TrimEnd('.');
        var isProviderOrigin = IsProviderOriginMatch(uri, providerBaseUri);
        var allowLoopback = isDevOrTest && profile == OutboundEgressProfile.MediaProvider && isProviderOrigin;

        if (IPAddress.TryParse(host, out var literalIp))
        {
            if (!allowLoopback || !IPAddress.IsLoopback(literalIp) || literalIp.IsIPv4MappedToIPv6)
            {
                throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"Direct IP literal '{host}' is blocked.");
            }
        }

        EnsureHostAllowed(host, profile, isProviderOrigin);

        var addresses = await _dnsResolver(host, ct).ConfigureAwait(false);
        if (addresses.Length == 0)
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"DNS returned no addresses for '{host}'.");
        }

        foreach (var addr in addresses)
        {
            if (IsBlockedIpAddress(addr, allowLoopback))
            {
                throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"Resolved IP '{addr}' falls in a blocked CIDR range.");
            }
        }

        _pinnedDns[host] = (addresses, _timeProvider.GetUtcNow() + s_pinTtl);
        return new ValidatedEgressTarget(uri, host, uri.Port, addresses, isProviderOrigin);
    }

    /// <inheritdoc />
    public async Task<IPAddress> ResolveAndPinAddressAsync(string host, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var addresses = await _dnsResolver(host.Trim(), ct).ConfigureAwait(false);
        foreach (var addr in addresses)
        {
            if (!IsBlockedIpAddress(addr))
            {
                return addr;
            }
        }

        throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"No valid public IP resolved for '{host}'.");
    }

    /// <inheritdoc />
    public Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> CreatePinnedConnectCallback(
        OutboundEgressProfile profile,
        Uri? providerBaseUri = null) =>
        async (ctx, ct) =>
        {
            var uri = ctx.InitialRequestMessage?.RequestUri
                ?? new Uri($"{(ctx.DnsEndPoint.Port == 443 ? "https" : "http")}://{ctx.DnsEndPoint.Host}:{ctx.DnsEndPoint.Port}");
            var validated = await ValidateUriAsync(uri, profile, providerBaseUri, ct).ConfigureAwait(false);
            return await _connectAsync(new IPEndPoint(validated.PinnedAddresses[0], validated.Port), ct).ConfigureAwait(false);
        };

    /// <summary>Returns <see langword="true"/> when <paramref name="ip"/> falls in loopback, private, link-local, CGNAT, metadata, ULA, or mapped ranges.</summary>
    /// <param name="ip">IP address to inspect.</param>
    /// <returns><see langword="true"/> when blocked.</returns>
    public static bool IsBlockedIpAddress(IPAddress ip) => IsBlockedIpAddress(ip, allowLoopback: false);

    private static bool IsBlockedIpAddress(IPAddress ip, bool allowLoopback)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            return true;
        }

        if (IPAddress.IsLoopback(ip))
        {
            return !allowLoopback;
        }

        if (IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip) || IPAddress.None.Equals(ip))
        {
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            Span<byte> b = stackalloc byte[4];
            ip.TryWriteBytes(b, out _);
            return b[0] == 0
                || b[0] == 10
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                || b[0] == 127
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || b[0] >= 224;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || ip.IsIPv6Teredo || ip.IsIPv6UniqueLocal)
            {
                return true;
            }

            Span<byte> b = stackalloc byte[16];
            ip.TryWriteBytes(b, out _);
            return (b[0] & 0xFE) == 0xFC || b[0] == 0xFF;
        }

        return true;
    }

    /// <summary>Matches <paramref name="candidateHost"/> against an exact host or safe multi-label wildcard pattern (<c>*.example.com</c>).</summary>
    /// <param name="candidateHost">Normalized candidate hostname.</param>
    /// <param name="pattern">Exact host or wildcard pattern.</param>
    /// <returns><see langword="true"/> when permitted; otherwise <see langword="false"/>.</returns>
    public static bool IsHostMatch(string candidateHost, string pattern)
    {
        var normalizedPattern = pattern.Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(normalizedPattern) || normalizedPattern == "*" || normalizedPattern == "*.*")
        {
            return false;
        }

        if (IPAddress.TryParse(normalizedPattern.Trim('[', ']'), out _))
        {
            return false;
        }

        if (normalizedPattern.StartsWith("*.", StringComparison.Ordinal))
        {
            var suffix = normalizedPattern[1..];
            var rootDomain = suffix[1..];
            if (rootDomain.Contains('*', StringComparison.Ordinal) || !rootDomain.Contains('.', StringComparison.Ordinal))
            {
                return false;
            }

            return candidateHost.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                && candidateHost.Length > suffix.Length;
        }

        return !normalizedPattern.Contains('*', StringComparison.Ordinal)
            && string.Equals(candidateHost, normalizedPattern, StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureHostAllowed(string host, OutboundEgressProfile profile, bool isProviderOrigin)
    {
        if (profile == OutboundEgressProfile.MediaProvider && isProviderOrigin)
        {
            return;
        }

        var key = profile == OutboundEgressProfile.UserAttachment ? AttachmentAllowListKey : MediaAllowListKey;
        var allowList = _configuration.GetSection(key).Get<string[]>() ?? [];
        if (allowList.Length == 0)
        {
            throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"Empty allow-list '{key}' denies external host '{host}'.");
        }

        foreach (var entry in allowList)
        {
            if (!string.IsNullOrWhiteSpace(entry) && IsHostMatch(host, entry))
            {
                return;
            }
        }

        throw new EgressValidationException(UnsafeEgressTargetErrorCode, $"Host '{host}' is not allowed by '{key}'.");
    }

    private static bool IsProviderOriginMatch(Uri candidate, Uri? providerBaseUri) =>
        providerBaseUri is not null
        && providerBaseUri.IsAbsoluteUri
        && string.Equals(candidate.Scheme, providerBaseUri.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(candidate.IdnHost.Trim('[', ']'), providerBaseUri.IdnHost.Trim('[', ']'), StringComparison.OrdinalIgnoreCase)
        && candidate.Port == providerBaseUri.Port;

    private static bool IsDevOrTest(IHostEnvironment env) =>
        env.IsDevelopment()
        || string.Equals(env.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase)
        || string.Equals(env.EnvironmentName, "IntegrationTest", StringComparison.OrdinalIgnoreCase);

    private static async ValueTask<Stream> ConnectSocketAsync(IPEndPoint endPoint, CancellationToken ct)
    {
        var socket = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(endPoint, ct).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
