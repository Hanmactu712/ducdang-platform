using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Snapshot of Firebase JWKS cache freshness and upstream refresh status.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record JwksHealthSnapshot(
    bool HasSigningKeys,
    DateTimeOffset? LastSuccessUtc,
    DateTimeOffset? LastFailureUtc,
    string? LastError,
    bool IsStale,
    bool IsExpired);

/// <summary>
/// Provides a single host-wide <see cref="IConfigurationManager{OpenIdConnectConfiguration}"/>
/// shared between ASP.NET Core <c>JwtBearer</c> and <c>FirebaseTokenValidator</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IFirebaseJwksProvider
{
    /// <summary>Shared OIDC/JWKS configuration manager.</summary>
    IConfigurationManager<OpenIdConnectConfiguration> ConfigurationManager { get; }

    /// <summary>Returns the current JWKS cache freshness snapshot.</summary>
    JwksHealthSnapshot GetHealthSnapshot(TimeProvider timeProvider);
}

/// <summary>
/// Default <see cref="IFirebaseJwksProvider"/> wrapping <see cref="ConfigurationManager{OpenIdConnectConfiguration}"/>
/// with refresh tracking for <see cref="FirebaseJwksHealthCheck"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class FirebaseJwksProvider : IFirebaseJwksProvider
{
    private readonly KernelFirebaseAuthOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly TrackingConfigurationManager _manager;

    /// <summary>Firebase Jwks Provider.</summary>
    /// <param name="options">options.</param>
    /// <param name="timeProvider">time Provider.</param>
    /// <param name="environment">environment.</param>
    /// <param name="backchannelHandler">backchannel Handler.</param>
    public FirebaseJwksProvider(
        IOptions<KernelFirebaseAuthOptions> options,
        TimeProvider? timeProvider = null,
        IHostEnvironment? environment = null,
        HttpMessageHandler? backchannelHandler = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;

        var metadataAddress = string.IsNullOrWhiteSpace(_options.ProjectId) && string.IsNullOrWhiteSpace(_options.MetadataAddress)
            ? "https://securetoken.google.com/platform-test/.well-known/openid-configuration"
            : _options.ResolveMetadataAddress();

        var requireHttps = _options.RequireHttpsMetadata
            ?? !KernelTestAuthMarker.IsTestEnvironment(environment);

        // Custom backchannelHandler is strictly for deterministic test/mock JWKS transports (Constitution IV, B7).
        var baseRetriever = backchannelHandler is not null
            ? new HttpDocumentRetriever(new HttpClient(backchannelHandler)) { RequireHttps = requireHttps }
            : new HttpDocumentRetriever { RequireHttps = requireHttps };

        TrackingConfigurationManager? tracker = null;
        var trackingRetriever = new TrackingDocumentRetriever(
            baseRetriever,
            onFetchSuccess: () => tracker?.RecordUpstreamFetchSuccess(),
            onFetchFailure: ex => tracker?.RecordUpstreamFetchFailure(ex));

        var inner = new ConfigurationManager<OpenIdConnectConfiguration>(
            metadataAddress,
            new OpenIdConnectConfigurationRetriever(),
            trackingRetriever)
        {
            AutomaticRefreshInterval = TimeSpan.FromMinutes(_options.JwksCacheRefreshIntervalMinutes),
            RefreshInterval = TimeSpan.FromMinutes(1)
        };

        tracker = new TrackingConfigurationManager(inner, _timeProvider);
        _manager = tracker;
    }

    /// <inheritdoc />
    public IConfigurationManager<OpenIdConnectConfiguration> ConfigurationManager => _manager;

    /// <inheritdoc />
    public JwksHealthSnapshot GetHealthSnapshot(TimeProvider timeProvider)
    {
        var (config, lastSuccess, lastFailure, lastError) = _manager.GetState();
        var hasKeys = config?.SigningKeys.Count > 0;
        var isStale = lastFailure.HasValue && (!lastSuccess.HasValue || lastFailure.Value >= lastSuccess.Value);
        var isExpired = !hasKeys
            || !lastSuccess.HasValue
            || (timeProvider.GetUtcNow() - lastSuccess.Value) > TimeSpan.FromHours(_options.JwksMaxStaleHours);

        return new JwksHealthSnapshot(
            HasSigningKeys: hasKeys,
            LastSuccessUtc: lastSuccess,
            LastFailureUtc: lastFailure,
            LastError: lastError,
            IsStale: isStale,
            IsExpired: isExpired);
    }

    private sealed class TrackingDocumentRetriever(
        IDocumentRetriever inner,
        Action onFetchSuccess,
        Action<Exception> onFetchFailure) : IDocumentRetriever
    {
        public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            try
            {
                var doc = await inner.GetDocumentAsync(address, cancel).ConfigureAwait(false);
                onFetchSuccess();
                return doc;
            }
            catch (Exception ex)
            {
                onFetchFailure(ex);
                throw;
            }
        }
    }

    private sealed class TrackingConfigurationManager(
        IConfigurationManager<OpenIdConnectConfiguration> inner,
        TimeProvider timeProvider) : IConfigurationManager<OpenIdConnectConfiguration>
    {
        private readonly object _gate = new();
        private OpenIdConnectConfiguration? _lastConfig;
        private DateTimeOffset? _lastSuccessUtc;
        private DateTimeOffset? _lastFailureUtc;
        private string? _lastError;

        public void RecordUpstreamFetchSuccess()
        {
            lock (_gate)
            {
                _lastSuccessUtc = timeProvider.GetUtcNow();
                _lastError = null;
            }
        }

        public void RecordUpstreamFetchFailure(Exception ex)
        {
            lock (_gate)
            {
                _lastFailureUtc = timeProvider.GetUtcNow();
                _lastError = ex.Message;
            }
        }

        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
        {
            try
            {
                var config = await inner.GetConfigurationAsync(cancel).ConfigureAwait(false);
                lock (_gate)
                {
                    if (config.SigningKeys.Count > 0)
                    {
                        _lastConfig = config;
                    }
                }

                return config;
            }
            catch (Exception ex)
            {
                lock (_gate)
                {
                    _lastFailureUtc = timeProvider.GetUtcNow();
                    _lastError = ex.Message;
                    if (_lastConfig is not null)
                    {
                        return _lastConfig;
                    }
                }

                throw;
            }
        }

        public void RequestRefresh() => inner.RequestRefresh();

        public (OpenIdConnectConfiguration? Config, DateTimeOffset? LastSuccess, DateTimeOffset? LastFailure, string? LastError) GetState()
        {
            lock (_gate)
            {
                return (_lastConfig, _lastSuccessUtc, _lastFailureUtc, _lastError);
            }
        }
    }
}
