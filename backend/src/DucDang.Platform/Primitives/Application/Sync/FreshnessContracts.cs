using System.Text.RegularExpressions;

namespace DucDang.Platform.Primitives.Application.Sync;

/// <summary>
/// Open, regex-validated logical freshness scope identifier replacing closed application enums in core.
/// </summary>
/// <remarks>
/// Valid scope names match <c>^[a-z][a-z0-9_-]{0,31}$</c>.
/// Applications register their permitted scopes via <see cref="IFreshnessScopeCatalog"/>.
/// </remarks>
public readonly partial record struct FreshnessScope : IEquatable<FreshnessScope>
{
    [GeneratedRegex("^[a-z][a-z0-9_-]{0,31}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ScopePattern();

    /// <summary>Normalized lowercase scope name.</summary>
    public string Value { get; }

    private FreshnessScope(string value)
    {
        Value = value;
    }

    /// <summary>Attempts to validate and construct a <see cref="FreshnessScope"/>.</summary>
    /// <param name="candidate">Raw scope name string.</param>
    /// <param name="scope">Validated scope when returning <see langword="true"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="candidate"/> satisfies the scope syntax; otherwise <see langword="false"/>.</returns>
    public static bool TryCreate(string? candidate, out FreshnessScope scope)
    {
        if (string.IsNullOrEmpty(candidate) || !ScopePattern().IsMatch(candidate))
        {
            scope = default;
            return false;
        }

        scope = new FreshnessScope(candidate);
        return true;
    }

    /// <summary>Parses and validates a <see cref="FreshnessScope"/>, throwing on invalid syntax.</summary>
    /// <param name="value">Scope name matching <c>^[a-z][a-z0-9_-]{0,31}$</c>.</param>
    /// <returns>Validated <see cref="FreshnessScope"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> violates scope naming rules.</exception>
    public static FreshnessScope Parse(string value)
    {
        if (!TryCreate(value, out var scope))
        {
            throw new ArgumentException(
                $"Freshness scope '{value}' must match ^[a-z][a-z0-9_-]{{0,31}}$.",
                nameof(value));
        }

        return scope;
    }

    /// <summary>Returns the underlying scope name string.</summary>
    /// <returns>Scope name value.</returns>
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>
/// Application-supplied catalog declaring valid <see cref="FreshnessScope"/> values and key constraints.
/// </summary>
/// <remarks>
/// Thread safety: implementations must be immutable or thread-safe singletons registered at startup.
/// </remarks>
public interface IFreshnessScopeCatalog
{
    /// <summary>All registered scopes accepted in sync-version headers.</summary>
    IReadOnlySet<FreshnessScope> RegisteredScopes { get; }

    /// <summary>Subset of scopes representing administrative catalog or configuration freshness.</summary>
    IReadOnlySet<FreshnessScope> AdminScopes { get; }

    /// <summary>Indicates whether <paramref name="scope"/> mandates a non-empty UUID resource key.</summary>
    /// <param name="scope">Registered scope to inspect.</param>
    /// <returns><see langword="true"/> when non-GUID keys must be rejected for this scope.</returns>
    bool RequiresGuidResourceKey(FreshnessScope scope);
}

/// <summary>
/// Configurable neutral wire header and pub/sub channel prefix conventions for core platform modules.
/// </summary>
/// <remarks>
/// Configuration section: <c>Platform:Wire</c>.
/// Defaults are application-neutral (<c>X-Sync-Version</c>, <c>x-source-service</c>, <c>ws:revoke</c>);
/// consuming applications may bind custom header prefixes for client compatibility.
/// </remarks>
public sealed class PlatformWireConventionsOptions
{
    /// <summary>Configuration section name (<c>Platform:Wire</c>).</summary>
    public const string SectionName = "Platform:Wire";

    /// <summary>Response header carrying post-mutation sync version tokens.</summary>
    public string SyncVersionHeader { get; set; } = "X-Sync-Version";

    /// <summary>Request header requesting bounded read-your-writes freshness wait.</summary>
    public string MinSyncVersionHeader { get; set; } = "X-Min-Sync-Version";

    /// <summary>Messaging envelope metadata header identifying the publishing service.</summary>
    public string SourceServiceHeader { get; set; } = "x-source-service";

    /// <summary>Messaging envelope metadata header carrying the deterministic partition key.</summary>
    public string PartitionKeyHeader { get; set; } = "x-partition-key";

    /// <summary>HTTP and messaging correlation ID header name.</summary>
    public string CorrelationIdHeader { get; set; } = "X-Correlation-Id";

    /// <summary>Distributed pub/sub channel used to broadcast live WebSocket session revocations.</summary>
    public string WebSocketRevokeChannel { get; set; } = "ws:revoke";
}

/// <summary>
/// Parsed freshness requirement entry extracted from a read-your-writes header.
/// </summary>
/// <param name="Scope">Validated registered freshness scope.</param>
/// <param name="ResourceKey">Normalized resource key (canonical <c>D</c>-formatted GUID or bounded string key).</param>
/// <param name="MinVersion">Minimum required monotonic version (<c>&gt;= 1</c>).</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public readonly record struct SyncVersionRequirement(
    FreshnessScope Scope,
    string ResourceKey,
    long MinVersion)
{
    /// <summary>Parsed non-empty <see cref="Guid"/> when <see cref="ResourceKey"/> is a UUID; otherwise <see langword="null"/>.</summary>
    public Guid? ResourceId =>
        Guid.TryParse(ResourceKey, out var parsed) && parsed != Guid.Empty ? parsed : null;
}

/// <summary>
/// Formats and validates sync-version headers against an application's <see cref="IFreshnessScopeCatalog"/>
/// and configured <see cref="PlatformWireConventionsOptions"/>.
/// </summary>
/// <remarks>
/// Thread safety: stateless over immutable catalog and options; safe for singleton registration.
/// </remarks>
public sealed partial class SyncFreshnessHeaderParser
{
    /// <summary>Maximum number of comma-separated freshness tokens permitted per header.</summary>
    public const int MaxTokensPerHeader = 8;

    /// <summary>Maximum allowed character length for a resource key segment.</summary>
    public const int MaxResourceKeyLength = 128;

    private readonly IFreshnessScopeCatalog _catalog;
    private readonly PlatformWireConventionsOptions _options;

    [GeneratedRegex("^[a-zA-Z0-9._:-]{1,128}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ResourceKeyPattern();

    [GeneratedRegex("^([a-z][a-z0-9_-]{0,31}):([a-zA-Z0-9._:-]{1,128}):([0-9]+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex TokenPattern();

    /// <summary>Initializes a parser using the application's scope catalog and wire header conventions.</summary>
    /// <param name="catalog">Registered freshness scope catalog.</param>
    /// <param name="options">Configured header name conventions.</param>
    public SyncFreshnessHeaderParser(IFreshnessScopeCatalog catalog, PlatformWireConventionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);
        _catalog = catalog;
        _options = options;
    }

    /// <summary>Configured response header name emitted after mutations.</summary>
    public string SyncVersionResponseHeader => _options.SyncVersionHeader;

    /// <summary>Configured request header name accepted on read endpoints.</summary>
    public string MinSyncVersionRequestHeader => _options.MinSyncVersionHeader;

    /// <summary>Formats a GUID-keyed freshness token.</summary>
    /// <param name="scope">Registered freshness scope.</param>
    /// <param name="resourceId">Resource identifier.</param>
    /// <param name="version">Non-negative monotonic sync version.</param>
    /// <returns>Formatted token <c>&lt;scope&gt;:&lt;guid&gt;:&lt;version&gt;</c>.</returns>
    public string Format(FreshnessScope scope, Guid resourceId, long version) =>
        Format(scope, resourceId.ToString("D"), version);

    /// <summary>Formats a string-keyed freshness token.</summary>
    /// <param name="scope">Registered freshness scope.</param>
    /// <param name="resourceKey">Bounded resource key matching <c>^[a-zA-Z0-9._:-]{1,128}$</c>.</param>
    /// <param name="version">Non-negative monotonic sync version.</param>
    /// <returns>Formatted token <c>&lt;scope&gt;:&lt;resourceKey&gt;:&lt;version&gt;</c>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="scope"/> is unregistered or <paramref name="resourceKey"/> is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="version"/> is negative.</exception>
    public string Format(FreshnessScope scope, string resourceKey, long version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceKey);
        if (!_catalog.RegisteredScopes.Contains(scope))
        {
            throw new ArgumentException($"Freshness scope '{scope}' is not registered in the active catalog.", nameof(scope));
        }

        var trimmedKey = resourceKey.Trim();
        if (!ResourceKeyPattern().IsMatch(trimmedKey))
        {
            throw new ArgumentException($"Resource key '{resourceKey}' contains disallowed characters or exceeds {MaxResourceKeyLength} chars.", nameof(resourceKey));
        }

        if (version < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Sync version cannot be negative.");
        }

        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{scope.Value}:{trimmedKey}:{version}");
    }

    /// <summary>Attempts to parse a comma-separated freshness header into validated requirements.</summary>
    /// <param name="headerValue">Raw header value.</param>
    /// <param name="requirements">Parsed read-only list on success; empty list on failure.</param>
    /// <returns><see langword="true"/> if all tokens are valid and registered; otherwise <see langword="false"/>.</returns>
    public bool TryParse(string? headerValue, out IReadOnlyList<SyncVersionRequirement> requirements)
    {
        requirements = Array.Empty<SyncVersionRequirement>();
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return false;
        }

        var rawTokens = headerValue.Split(',', StringSplitOptions.TrimEntries);
        if (rawTokens.Length is 0 or > MaxTokensPerHeader)
        {
            return false;
        }

        var parsed = new List<SyncVersionRequirement>(rawTokens.Length);
        foreach (var rawToken in rawTokens)
        {
            if (string.IsNullOrEmpty(rawToken))
            {
                return false;
            }

            var match = TokenPattern().Match(rawToken);
            if (!match.Success)
            {
                return false;
            }

            if (!FreshnessScope.TryCreate(match.Groups[1].Value, out var scope)
                || !_catalog.RegisteredScopes.Contains(scope))
            {
                return false;
            }

            var rawKey = match.Groups[2].Value;
            if (Guid.TryParse(rawKey, out var parsedGuid))
            {
                if (parsedGuid == Guid.Empty)
                {
                    return false;
                }

                rawKey = parsedGuid.ToString("D");
            }
            else if (_catalog.RequiresGuidResourceKey(scope))
            {
                return false;
            }

            if (!long.TryParse(match.Groups[3].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var minVersion)
                || minVersion < 1)
            {
                return false;
            }

            parsed.Add(new SyncVersionRequirement(scope, rawKey, minVersion));
        }

        requirements = parsed;
        return true;
    }
}

/// <summary>
/// Performs bounded read-your-writes waiting against local projection tables.
/// </summary>
/// <remarks>
/// Used to honor freshness request headers or brief onboarding grace windows without unbounded client polling.
/// </remarks>
public interface IBoundedSyncWaiter
{
    /// <summary>Repeatedly evaluates <paramref name="readinessCheck"/> until ready or the bounded wait expires.</summary>
    /// <param name="readinessCheck">Async predicate returning <see langword="true"/> once target state is visible.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    /// <returns><see langword="true"/> if ready before timeout; otherwise <see langword="false"/>.</returns>
    Task<bool> WaitForSyncAsync(
        Func<CancellationToken, Task<bool>> readinessCheck,
        CancellationToken cancellationToken = default);
}
