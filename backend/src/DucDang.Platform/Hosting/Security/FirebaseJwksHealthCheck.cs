using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Readiness health check reporting Firebase JWKS signing-key availability:
/// <list type="bullet">
/// <item><c>Healthy</c>: signing keys loaded and fresh.</item>
/// <item><c>Degraded</c>: upstream refresh failed while cached keys remain within the max-stale window.</item>
/// <item><c>Unhealthy</c>: no signing keys available or cached keys expired.</item>
/// </list>
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class FirebaseJwksHealthCheck(
    IFirebaseJwksProvider jwksProvider,
    TimeProvider? timeProvider = null,
    IHostEnvironment? environment = null,
    KernelTestAuthMarker? testAuthMarker = null) : IHealthCheck
{
    private readonly IFirebaseJwksProvider _jwksProvider = jwksProvider ?? throw new ArgumentNullException(nameof(jwksProvider));
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>Check Health Async.</summary>
    /// <param name="context">context.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var snapshot = _jwksProvider.GetHealthSnapshot(_timeProvider);

        if (KernelTestAuthMarker.IsEnabled(environment, testAuthMarker)
            && !snapshot.HasSigningKeys
            && !snapshot.LastFailureUtc.HasValue)
        {
            return HealthCheckResult.Healthy("Firebase JWKS validation bypassed in test authentication mode.");
        }

        if (!snapshot.HasSigningKeys && !snapshot.LastFailureUtc.HasValue)
        {
            try
            {
                await _jwksProvider.ConfigurationManager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Failed to fetch initial Firebase JWKS signing keys.", ex);
            }

            snapshot = _jwksProvider.GetHealthSnapshot(_timeProvider);
        }

        if (!snapshot.HasSigningKeys || snapshot.IsExpired)
        {
            return HealthCheckResult.Unhealthy(
                string.IsNullOrWhiteSpace(snapshot.LastError)
                    ? "Firebase JWKS signing keys are unavailable or expired."
                    : $"Firebase JWKS signing keys are unavailable or expired: {snapshot.LastError}");
        }

        if (snapshot.IsStale)
        {
            return HealthCheckResult.Degraded(
                $"Firebase JWKS refresh failed ({snapshot.LastError}); serving unexpired cached signing keys.");
        }

        return HealthCheckResult.Healthy("Firebase JWKS signing keys are fresh.");
    }
}
