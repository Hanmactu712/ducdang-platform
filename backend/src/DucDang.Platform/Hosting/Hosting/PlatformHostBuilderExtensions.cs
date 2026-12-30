using FastEndpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using DucDang.Platform.Hosting.Cli;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Http;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Hosting.RateLimiting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Hosting.Sync;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Cli;
using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Application.Sync;
using DucDang.Platform.Primitives.Common.Security;
using Serilog;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Unified declarative bootstrap entry points (<see cref="AddPlatformHost"/>, <see cref="UsePlatformHost"/>,
/// <see cref="RunPlatformHostAsync"/>, and <see cref="VerifyRuntimeDatabasePrivilegesAsync"/>)
/// enforcing the fixed 12-step HTTP pipeline and two-stage CLI dispatch.
/// </summary>
/// <remarks>
/// Pipeline ordering: ForwardedHeaders → CorrelationId → Redacted RequestLogging → SecurityHeaders → CORS →
/// ExceptionHandler (RFC 7807) → BodySizeLimit → Authentication → RateLimiter → Authorization (+ Anti-CSRF &amp;
/// lifecycle guards) → WebSockets (opt-in) → Health / Endpoints / GraphQL / OpenAPI.
/// Always enforces <c>ValidateScopes = true</c> and <c>ValidateOnBuild = true</c> across all environments (Constitution B1).
/// </remarks>
public static class PlatformHostBuilderExtensions
{
    /// <summary>Registers core platform hosting services, layered configuration, and validators.</summary>
    /// <param name="builder">Web application builder.</param>
    /// <param name="serviceName">Kebab-case service identifier.</param>
    /// <param name="configureProfile">Optional profile customization callback.</param>
    /// <returns>The configured <paramref name="builder"/>.</returns>
    public static WebApplicationBuilder AddPlatformHost(
        this WebApplicationBuilder builder,
        string serviceName,
        Action<PlatformHostProfile>? configureProfile = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        builder.Host.UseDefaultServiceProvider((_, spOptions) =>
        {
            spOptions.ValidateScopes = true;
            spOptions.ValidateOnBuild = true;
        });

        builder.InsertPlatformBaseConfiguration();
        builder.Configuration.AddKernelSecretResolution(builder.Environment);

        var profile = new PlatformHostProfile { ServiceName = serviceName };
        configureProfile?.Invoke(profile);

        builder.Services.AddSingleton(profile);
        builder.Services.AddSingleton(profile.CliCommands);

        builder.Services.AddOptions<PlatformHostOptions>()
            .Bind(builder.Configuration.GetSection(PlatformHostOptions.SectionName))
            .PostConfigure(opts =>
            {
                if (string.IsNullOrWhiteSpace(opts.ServiceName))
                {
                    opts.ServiceName = serviceName;
                }

                if (string.IsNullOrWhiteSpace(opts.DatabaseSchema)
                    && !string.IsNullOrWhiteSpace(profile.DatabaseSchema))
                {
                    opts.DatabaseSchema = profile.DatabaseSchema;
                }

                profile.ConfigureHostOptions?.Invoke(opts);
            })
            .ValidateOnStart();
        builder.Services.TryAddSingleton<IValidateOptions<PlatformHostOptions>, PlatformHostOptionsValidator>();

        builder.Services.AddOptions<PlatformWireConventionsOptions>()
            .Bind(builder.Configuration.GetSection(PlatformWireConventionsOptions.SectionName))
            .PostConfigure(opts =>
            {
                if (profile.WireConventions is { } custom)
                {
                    opts.SyncVersionHeader = custom.SyncVersionHeader;
                    opts.MinSyncVersionHeader = custom.MinSyncVersionHeader;
                    opts.SourceServiceHeader = custom.SourceServiceHeader;
                    opts.PartitionKeyHeader = custom.PartitionKeyHeader;
                    opts.CorrelationIdHeader = custom.CorrelationIdHeader;
                    opts.WebSocketRevokeChannel = custom.WebSocketRevokeChannel;
                }
            })
            .ValidateOnStart();

        builder.Services.AddOptions<KernelDatabaseMigrationOptions>()
            .Bind(builder.Configuration.GetSection(KernelDatabaseMigrationOptions.SectionName))
            .ValidateOnStart();
        builder.Services.TryAddSingleton<IValidateOptions<KernelDatabaseMigrationOptions>, KernelDatabaseMigrationOptionsValidator>();

        builder.Services.AddOptions<HostOptions>()
            .Configure<IOptions<PlatformHostOptions>>((hostOpts, platformOpts) =>
            {
                var drainSeconds = Math.Clamp(
                    platformOpts.Value.ShutdownDrainTimeoutSeconds,
                    PlatformHostOptions.MinShutdownDrainTimeoutSeconds,
                    PlatformHostOptions.MaxShutdownDrainTimeoutSeconds);
                hostOpts.ShutdownTimeout = TimeSpan.FromSeconds(drainSeconds);
            });

        if (profile.ConfigureBodySizeErrorCodes is not null)
        {
            builder.Services.Configure(profile.ConfigureBodySizeErrorCodes);
        }

        builder.Services.AddPlatformObservability(
            serviceName,
            builder.Configuration,
            builder.Environment,
            profile.AdditionalMeterNames,
            profile.ConfigureMetrics);
        builder.Services.AddKernelForwardedHeaders(builder.Configuration);
        builder.Services.AddCorsConfiguration(builder.Configuration, builder.Environment);
        builder.Services.AddPlatformAuthentication(builder.Configuration, builder.Environment);
        builder.Services.AddKernelAuthorization(builder.Configuration, profile.ConfigureAuthorization);
        builder.Services.AddKernelRateLimiting(builder.Configuration, profile.ConfigureRateLimiting);

        if (profile.EnableProblemDetails)
        {
            builder.Services.AddProblemDetails();
        }

        builder.Services.AddKernelHealthChecks(
            builder.Configuration,
            profile.IncludeFirebaseJwksHealthCheck,
            profile.ConfigureHealthChecks);

        if (profile.EnableFastEndpoints)
        {
            if (profile.ConfigureFastEndpoints is not null)
            {
                builder.Services.AddFastEndpoints(profile.ConfigureFastEndpoints);
            }
            else
            {
                builder.Services.AddFastEndpoints();
            }

            builder.Services.AddKernelOpenApi(
                profile.OpenApiTitle ?? $"{serviceName} API",
                builder.Environment,
                profile.ConfigureOpenApi);
        }

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<IOutboundEgressValidator, OutboundEgressValidator>();
        builder.Services.TryAddSingleton<IDatabasePrivilegeGuard, KernelDatabasePrivilegeGuard>();
        builder.Services.TryAddScoped<ICanonicalUserIdResolver, DefaultCanonicalUserIdResolver>();
        builder.Services.AddOptions<BoundedSyncWaiterOptions>()
            .Bind(builder.Configuration.GetSection(BoundedSyncWaiterOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.TryAddSingleton<IBoundedSyncWaiter, BoundedSyncWaiter>();

        profile.ConfigureGraphQlServices?.Invoke(builder.Services, builder.Configuration, builder.Environment, profile);

        if (profile.EnableFileStorage)
        {
            builder.Services.AddPlatformStorage(opts =>
            {
                builder.Configuration.GetSection(PlatformFileStorageOptions.SectionName).Bind(opts);
                if (string.IsNullOrWhiteSpace(opts.Namespace) || string.Equals(opts.Namespace, "default", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Namespace = serviceName;
                }
            });
        }

        profile.ConfigureMessaging?.Invoke(builder.Host, builder.Configuration, builder.Environment);

        return builder;
    }

    /// <summary>Configures the fixed 12-step HTTP middleware pipeline on <paramref name="app"/>.</summary>
    /// <param name="app">Built web application.</param>
    /// <returns>The configured <paramref name="app"/>.</returns>
    public static WebApplication UsePlatformHost(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var profile = app.Services.GetRequiredService<PlatformHostProfile>();
        var authOptions = app.Services.GetService<IOptions<KernelAuthorizationOptions>>()?.Value
            ?? new KernelAuthorizationOptions();

        // 1. ForwardedHeaders
        app.UseForwardedHeaders();

        // 2. CorrelationIdMiddleware
        app.UseMiddleware<CorrelationIdMiddleware>();

        // 3. Redacted Serilog request logging
        app.UseSerilogRequestLogging(opts =>
        {
            opts.MessageTemplate = ObservabilityExtensions.RequestLoggingTemplate;
            opts.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            {
                var redactedQuery = PlatformRedactionRules.RedactQueryString(httpContext.Request.QueryString.Value);
                if (!string.IsNullOrEmpty(redactedQuery))
                {
                    diagnosticContext.Set("QueryString", redactedQuery);
                }
            };
        });

        // 4. Security headers
        app.UseMiddleware<SecurityHeadersMiddleware>();

        // 5. CORS
        app.UseCorsConfiguration();

        // 6. RFC 7807 exception handler
        app.UseMiddleware<KernelExceptionHandlerMiddleware>();

        // 7. Streaming request body-size limit
        app.UseMiddleware<KernelBodySizeLimitMiddleware>();

        // 8. Authentication
        app.UseAuthentication();

        // 9. RateLimiting
        app.UseRateLimiter();

        // 10. Pre-auth / auth / lifecycle / post-auth hooks
        profile.ConfigurePreAuthorizationMiddleware?.Invoke(app);
        app.UseAuthorization();
        profile.ConfigurePreLifecycleMiddleware?.Invoke(app);
        app.UseMiddleware<UserLifecycleGuardMiddleware>();
        profile.ConfigurePostAuthorizationMiddleware?.Invoke(app);

        // 11. WebSockets (opt-in only)
        if (profile.EnableWebSockets)
        {
            app.UseWebSockets();
        }

        // 12. Health, FastEndpoints, OpenAPI, GraphQL, custom endpoints & policy validation
        app.MapKernelHealthChecks();

        if (profile.EnableFastEndpoints)
        {
            if (profile.ConfigureFastEndpointsApp is not null)
            {
                app.UseFastEndpoints(profile.ConfigureFastEndpointsApp);
            }
            else
            {
                app.UseFastEndpoints();
            }

            app.UseKernelOpenApi();
        }

        profile.MapGraphQlEndpoints?.Invoke(app, profile);
        profile.ConfigureAdditionalEndpoints?.Invoke(app);

        KernelEndpointPolicyValidator.ValidateAllEndpointsHavePolicy(app, authOptions, app.Environment);
        return app;
    }

    /// <summary>
    /// Attempts Stage-1 pre-boot CLI dispatch (<c>--migrate-only</c>, <c>migrate</c>, <c>reconcile-streams</c>)
    /// before HTTP binding, runtime privilege verification, workers, or broker listeners start.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="registry">Configured CLI registry.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Process exit code when handled; <see langword="null"/> when normal host boot should continue.</returns>
    public static async Task<int?> TryRunPreBootCliAsync(
        string[] args,
        HostCliCommandRegistry registry,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(registry);

        return await registry
            .TryExecuteStageAsync(args, HostCliCommandStage.PreBoot, serviceProvider: null, ct)
            .ConfigureAwait(false);
    }

    /// <summary>Executes Stage-2 CLI commands (if present), runs startup migrations, or starts the HTTP server.</summary>
    /// <param name="app">Configured web application.</param>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="cancellationToken">Shutdown cancellation token.</param>
    /// <returns>Process exit code.</returns>
    public static async Task<int> RunPlatformHostAsync(
        this WebApplication app,
        string[]? args = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        args ??= [];

        if (app.Configuration is IConfigurationRoot configRoot)
        {
            var registeredKeys = app.Services.GetService<KernelRegisteredSecretKeySet>()?.Keys;
            var providerKeys = KernelSecretFileSourceGuard.CollectRegisteredSecretKeys(
                app.Services.GetServices<IServiceSecretKeyProvider>());
            var mergedKeys = new HashSet<string>(providerKeys, StringComparer.OrdinalIgnoreCase);
            if (registeredKeys is not null)
            {
                mergedKeys.UnionWith(registeredKeys);
            }

            KernelSecretFileSourceGuard.ValidateNoLiteralSecretsInJsonProviders(
                configRoot,
                app.Environment,
                mergedKeys);
        }

        var profile = app.Services.GetRequiredService<PlatformHostProfile>();
        var stage2Exit = await profile.CliCommands
            .TryExecuteStageAsync(args, HostCliCommandStage.HostInitialized, app.Services, cancellationToken)
            .ConfigureAwait(false);
        if (stage2Exit.HasValue)
        {
            return stage2Exit.Value;
        }

        var cliRunner = profile.RunHostCliAsync
            ?? (app.Services.GetService<IKernelHostCliRunner>() is { } runner ? runner.RunAsync : null);
        if (cliRunner is not null
            && args.Length > 0
            && !args[0].StartsWith('-')
            && !args[0].Contains('=', StringComparison.Ordinal))
        {
            return await cliRunner(app, args).ConfigureAwait(false);
        }

        if (profile.RunStartupMigrationsAsync is not null)
        {
            await profile.RunStartupMigrationsAsync(app, cancellationToken).ConfigureAwait(false);
        }

        await app.RunAsync(cancellationToken).ConfigureAwait(false);
        return 0;
    }

    /// <summary>Verifies the runtime PostgreSQL role has DML-only privileges outside Development/Test.</summary>
    /// <param name="app">Built web application.</param>
    /// <param name="expectedSchema">Isolated PostgreSQL schema name.</param>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="connectionStringName">Optional named connection string.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Task completing once verified.</returns>
    public static async Task VerifyRuntimeDatabasePrivilegesAsync(
        this WebApplication app,
        string expectedSchema,
        string[]? args = null,
        string? connectionStringName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSchema);
        args ??= [];

        if (KernelSecretResolver.IsDevelopmentOrTest(app.Environment))
        {
            return;
        }

        if (args.Length > 0
            && !args[0].StartsWith('-')
            && !args[0].Contains('=', StringComparison.Ordinal))
        {
            return;
        }

        var runtimeCs = !string.IsNullOrWhiteSpace(connectionStringName)
            ? app.Configuration.GetConnectionString(connectionStringName)
                ?? app.Configuration.GetConnectionString("DefaultConnection")
            : app.Configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(runtimeCs)
            || runtimeCs.Contains("DataSource=", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await app.Services.GetRequiredService<IDatabasePrivilegeGuard>()
            .VerifyRuntimePrivilegesAsync(runtimeCs, expectedSchema, cancellationToken)
            .ConfigureAwait(false);
    }
}
