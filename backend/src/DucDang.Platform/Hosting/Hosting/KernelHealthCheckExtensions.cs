using DucDang.Platform.Hosting.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Registers standardized <c>/health/live</c> (process-only) and <c>/health/ready</c>
/// (direct infrastructure dependencies + Firebase JWKS availability) endpoints.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelHealthCheckExtensions
{
    /// <summary>Live Path constant.</summary>
    public const string LivePath = "/health/live";
    /// <summary>Ready Path constant.</summary>
    public const string ReadyPath = "/health/ready";
    /// <summary>Ready Tag constant.</summary>
    public const string ReadyTag = "ready";

    /// <summary>Add Kernel Health Checks.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="includeFirebaseJwks">include Firebase Jwks.</param>
    /// <param name="configure">configure.</param>
    /// <returns>Operation result.</returns>
    public static IHealthChecksBuilder AddKernelHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration,
        bool includeFirebaseJwks = true,
        Action<IHealthChecksBuilder, IConfiguration>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var builder = services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

        if (includeFirebaseJwks)
        {
            builder.AddCheck<FirebaseJwksHealthCheck>("firebase-jwks", tags: [ReadyTag]);
        }

        configure?.Invoke(builder, configuration);
        return builder;
    }

    /// <summary>Map Kernel Health Checks.</summary>
    /// <param name="app">app.</param>
    /// <returns>Operation result.</returns>
    public static WebApplication MapKernelHealthChecks(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks(LivePath, new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live"),
            ResponseWriter = WriteMinimalHealthJsonAsync
        }).AllowAnonymous();

        app.MapHealthChecks(ReadyPath, new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag),
            ResultStatusCodes =
            {
                [HealthStatus.Healthy] = StatusCodes.Status200OK,
                [HealthStatus.Degraded] = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
            },
            ResponseWriter = WriteMinimalHealthJsonAsync
        }).AllowAnonymous();

        return app;
    }

    private static Task WriteMinimalHealthJsonAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => e.Value.Status.ToString())
        };
        return context.Response.WriteAsJsonAsync(payload);
    }
}
