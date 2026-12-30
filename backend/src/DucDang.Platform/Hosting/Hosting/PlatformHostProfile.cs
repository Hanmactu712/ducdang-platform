using FastEndpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSwag.Generation.AspNetCore;
using OpenTelemetry.Metrics;
using DucDang.Platform.Hosting.Cli;
using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Hosting.RateLimiting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Cli;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Application.Sync;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Declarative capability profile passed to <see cref="PlatformHostBuilderExtensions.AddPlatformHost"/>
/// so consuming applications opt strictly into the modules they require while keeping the host pipeline fixed.
/// </summary>
/// <remarks>
/// Disabled capabilities open zero external connections.
/// Staging/Production requires Redis strictly when <see cref="EnableGraphQlSubscriptions"/>,
/// <see cref="EnableDistributedRateLimiting"/>, or <see cref="EnableCloudBrokerLiveRuntimeOverrides"/> is enabled.
/// Zero <c>HotChocolate</c> dependency lives in <c>DucDang.Platform.Hosting</c>; GraphQL hosts attach via
/// <see cref="ConfigureGraphQlServices"/> and <see cref="MapGraphQlEndpoints"/>.
/// </remarks>
public sealed class PlatformHostProfile
{
    /// <summary>Service identifier (kebab-case).</summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Isolated PostgreSQL schema name.</summary>
    public string? DatabaseSchema { get; set; }

    /// <summary>Route governance role governing permitted endpoint categories.</summary>
    public HostRole HostRole { get; set; } = HostRole.Combined;

    /// <summary>Enables FastEndpoints registration and mapping.</summary>
    public bool EnableFastEndpoints { get; set; } = true;

    /// <summary>Optional FastEndpoints discovery customization callback.</summary>
    public Action<EndpointDiscoveryOptions>? ConfigureFastEndpoints { get; set; }

    /// <summary>Optional FastEndpoints runtime configuration callback.</summary>
    public Action<Config>? ConfigureFastEndpointsApp { get; set; }

    /// <summary>Enables read-only GraphQL query endpoints.</summary>
    public bool EnableGraphQl { get; set; }

    /// <summary>Authorization policy enforced on consumer GraphQL endpoints.</summary>
    public string GraphQlAuthorizationPolicy { get; set; } = KernelAuthPolicies.AuthenticatedUser;

    /// <summary>User lifecycle guard action applied to consumer GraphQL requests.</summary>
    public UserLifecycleAction GraphQlLifecycleAction { get; set; } = UserLifecycleAction.Standard;

    /// <summary>Enables isolated admin GraphQL query endpoints.</summary>
    public bool EnableAdminGraphQl { get; set; }

    /// <summary>Enables live multi-replica GraphQL subscriptions (triggers Redis requirement in Staging/Production).</summary>
    public bool EnableGraphQlSubscriptions { get; set; }

    /// <summary>Enables distributed Redis-backed rate limiting (triggers Redis requirement in Staging/Production).</summary>
    public bool EnableDistributedRateLimiting { get; set; }

    /// <summary>Enables cloud-broker live runtime override invalidation (triggers Redis requirement in Staging/Production).</summary>
    public bool EnableCloudBrokerLiveRuntimeOverrides { get; set; }

    /// <summary>Enables WebSocket upgrade middleware at Step 11.</summary>
    public bool EnableWebSockets { get; set; }

    /// <summary>Enables RFC 7807 ProblemDetails support.</summary>
    public bool EnableProblemDetails { get; set; } = true;

    /// <summary>Enables pluggable file storage registration.</summary>
    public bool EnableFileStorage { get; set; }

    /// <summary>Includes Firebase JWKS readiness health check when true.</summary>
    public bool IncludeFirebaseJwksHealthCheck { get; set; } = true;

    /// <summary>Optional OpenAPI document title.</summary>
    public string? OpenApiTitle { get; set; }

    /// <summary>Optional OpenAPI document generator customization callback.</summary>
    public Action<AspNetCoreOpenApiDocumentGeneratorSettings>? ConfigureOpenApi { get; set; }

    /// <summary>Optional additional OpenTelemetry meter names.</summary>
    public string[]? AdditionalMeterNames { get; set; }

    /// <summary>Optional opt-in OpenTelemetry <see cref="MeterProviderBuilder"/> customization hook.</summary>
    /// <remarks>
    /// Allows consuming hosts to register additional exporters (such as Prometheus) without pulling
    /// pre-release exporter dependencies into <c>DucDang.Platform</c>.
    /// </remarks>
    public Action<MeterProviderBuilder>? ConfigureMetrics { get; set; }

    /// <summary>Optional application-specific wire prefix overrides (defaults to neutral headers).</summary>
    public PlatformWireConventionsOptions? WireConventions { get; set; }

    /// <summary>Optional callback mutating <see cref="PlatformHostOptions"/>.</summary>
    public Action<PlatformHostOptions>? ConfigureHostOptions { get; set; }

    /// <summary>Optional callback mutating <see cref="KernelAuthorizationOptions"/>.</summary>
    public Action<KernelAuthorizationOptions>? ConfigureAuthorization { get; set; }

    /// <summary>Optional callback configuring rate-limiting policies.</summary>
    public Action<KernelRateLimitingBuilder>? ConfigureRateLimiting { get; set; }

    /// <summary>Optional callback configuring per-route 413 payload-too-large error codes.</summary>
    public Action<KernelBodySizeErrorCodeOptions>? ConfigureBodySizeErrorCodes { get; set; }

    /// <summary>Optional callback registering service-specific health checks.</summary>
    public Action<IHealthChecksBuilder, IConfiguration>? ConfigureHealthChecks { get; set; }

    /// <summary>Optional hook configuring messaging transport on the host builder.</summary>
    public Action<IHostBuilder, IConfiguration, IHostEnvironment>? ConfigureMessaging { get; set; }

    /// <summary>Optional callback registering GraphQL services (supplied by <c>DucDang.Platform.Read.GraphQL</c>).</summary>
    public Action<IServiceCollection, IConfiguration, IHostEnvironment, PlatformHostProfile>? ConfigureGraphQlServices { get; set; }

    /// <summary>Optional callback mapping GraphQL endpoints (supplied by <c>DucDang.Platform.Read.GraphQL</c>).</summary>
    public Action<WebApplication, PlatformHostProfile>? MapGraphQlEndpoints { get; set; }

    /// <summary>Optional async startup migration step gated by <see cref="KernelDatabaseMigrationRunner"/>.</summary>
    public Func<WebApplication, CancellationToken, Task>? RunStartupMigrationsAsync { get; set; }

    /// <summary>Optional hook executed immediately after Authorization and before user lifecycle guard.</summary>
    public Action<WebApplication>? ConfigurePreLifecycleMiddleware { get; set; }

    /// <summary>Optional hook executed at Step 10 prior to authorization.</summary>
    public Action<WebApplication>? ConfigurePreAuthorizationMiddleware { get; set; }

    /// <summary>Optional hook executed at Step 10 after user lifecycle guard.</summary>
    public Action<WebApplication>? ConfigurePostAuthorizationMiddleware { get; set; }

    /// <summary>Optional hook mapping additional endpoints at Step 12.</summary>
    public Action<WebApplication>? ConfigureAdditionalEndpoints { get; set; }

    /// <summary>Two-stage CLI command registry (Stage 1 pre-boot migrator + Stage 2 operational commands).</summary>
    public HostCliCommandRegistry CliCommands { get; } = new();

    /// <summary>Ordered migration steps executed by Stage-1 <c>--migrate-only</c>.</summary>
    public List<IMigrationStep> MigrationSteps { get; } = [];

    /// <summary>Optional Stage-2 CLI runner invoked for operational verbs (e.g. JasperFx commands).</summary>
    public Func<WebApplication, string[], Task<int>>? RunHostCliAsync { get; set; }

    /// <summary>Registers EF Core startup migrations using PostgreSQL session advisory locks.</summary>
    /// <typeparam name="TDbContext">EF Core DbContext type.</typeparam>
    /// <param name="schemaName">Target PostgreSQL schema name.</param>
    /// <returns>This <see cref="PlatformHostProfile"/> instance for chaining.</returns>
    public PlatformHostProfile MigrateEfCoreWithAdvisoryLock<TDbContext>(string schemaName)
        where TDbContext : DbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        DatabaseSchema ??= schemaName;
        var existing = RunStartupMigrationsAsync;
        RunStartupMigrationsAsync = async (app, ct) =>
        {
            if (existing is not null)
            {
                await existing(app, ct).ConfigureAwait(false);
            }

            await KernelDatabaseMigrationRunner.MigrateEfCoreWithAdvisoryLockAsync<TDbContext>(
                app.Services,
                app.Configuration,
                app.Environment,
                schemaName,
                ct).ConfigureAwait(false);
        };
        return this;
    }
}

/// <summary>
/// Stage-2 host CLI runner abstraction allowing messaging integrations (e.g. JasperFx) to register
/// operational CLI commands without coupling <c>DucDang.Platform.Hosting</c> to a specific broker package.
/// </summary>
/// <remarks>
/// Invoked only during Stage-2 (<see cref="HostCliCommandStage.HostInitialized"/>) after DI container build.
/// </remarks>
public interface IKernelHostCliRunner
{
    /// <summary>Executes operational CLI arguments against a built <see cref="WebApplication"/>.</summary>
    /// <param name="app">Built web application.</param>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Process exit code.</returns>
    Task<int> RunAsync(WebApplication app, string[] args);
}
