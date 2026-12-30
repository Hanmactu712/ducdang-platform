using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// DI and endpoint extensions configuring redacted Serilog sinks, W3C OpenTelemetry tracing, and OTLP-first metrics.
/// </summary>
/// <remarks>
/// Keeps zero public <c>/metrics</c> GET routes on primary application ports by default; opt-in scraping requires
/// <see cref="PlatformMetricsOptions.InternalScrapePort"/> and/or <see cref="PlatformMetricsOptions.ScrapeAuthorizationPolicy"/>.
/// </remarks>
public static class ObservabilityExtensions
{
    /// <summary>Standard Serilog HTTP request logging message template.</summary>
    public const string RequestLoggingTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    /// <summary>Registers redacted Serilog logging, OpenTelemetry tracing, and OTLP-first metrics.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="serviceName">Service identifier.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="environment">Optional hosting environment.</param>
    /// <param name="additionalMeterNames">Optional additional OpenTelemetry meter names.</param>
    /// <param name="configureMetrics">Optional opt-in <see cref="MeterProviderBuilder"/> configuration callback.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformObservability(
        this IServiceCollection services,
        string serviceName,
        IConfiguration configuration,
        IHostEnvironment? environment = null,
        string[]? additionalMeterNames = null,
        Action<MeterProviderBuilder>? configureMetrics = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddHttpContextAccessor();

        var loggingOpts = new PlatformLoggingOptions();
        configuration.GetSection(PlatformLoggingOptions.SectionName).Bind(loggingOpts);
        services.AddOptions<PlatformLoggingOptions>()
            .Bind(configuration.GetSection(PlatformLoggingOptions.SectionName))
            .ValidateOnStart();

        var metricsOpts = new PlatformMetricsOptions();
        configuration.GetSection(PlatformMetricsOptions.SectionName).Bind(metricsOpts);
        services.AddOptions<PlatformMetricsOptions>()
            .Bind(configuration.GetSection(PlatformMetricsOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<PlatformMetricsOptions>, PlatformMetricsOptionsValidator>();

        var envName = environment?.EnvironmentName
            ?? configuration["ASPNETCORE_ENVIRONMENT"]
            ?? Environments.Production;

        services.AddSerilog((sp, lc) =>
        {
            var accessor = sp.GetService<IHttpContextAccessor>();
            ConfigurePlatformLogger(lc, serviceName, envName, configuration, loggingOpts, accessor);
        });

        var configuredOtlp = metricsOpts.OtlpEndpoint
            ?? configuration["Otlp:Endpoint"]
            ?? configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var isTestEnv = string.Equals(envName, "Testing", StringComparison.OrdinalIgnoreCase)
            || string.Equals(envName, "IntegrationTest", StringComparison.OrdinalIgnoreCase);
        var enableOtlp = metricsOpts.ExportMode == MetricsExportMode.Otlp
            && (!isTestEnv || !string.IsNullOrWhiteSpace(configuredOtlp));
        var otlpEndpoint = string.IsNullOrWhiteSpace(configuredOtlp) ? "http://localhost:4317" : configuredOtlp;

        services.AddOpenTelemetry()
            .ConfigureResource(r => r
                .AddService(serviceName, serviceVersion: typeof(ObservabilityExtensions).Assembly.GetName().Version?.ToString() ?? "0.0.0")
                .AddAttributes([new KeyValuePair<string, object>("deployment.environment", envName)]))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(opts => opts.RecordException = true)
                    .AddHttpClientInstrumentation(opts => opts.RecordException = true)
                    .AddSource(PlatformTelemetryMeters.ActivitySourceName)
                    .AddSource("Wolverine")
                    .AddProcessor(new RedactingActivityProcessor());

                if (enableOtlp)
                {
                    tracing.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter(PlatformTelemetryMeters.MeterName);

                if (additionalMeterNames is not null)
                {
                    foreach (var meterName in additionalMeterNames)
                    {
                        if (!string.IsNullOrWhiteSpace(meterName))
                        {
                            metrics.AddMeter(meterName);
                        }
                    }
                }

                if (enableOtlp)
                {
                    metrics.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }

                configureMetrics?.Invoke(metrics);

            });

        return services;
    }

    /// <summary>Configures a Serilog <see cref="LoggerConfiguration"/> with redaction and the selected sink format.</summary>
    /// <param name="loggerConfiguration">Serilog logger configuration.</param>
    /// <param name="serviceName">Service name.</param>
    /// <param name="environmentName">Environment name.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="loggingOptions">Sink format options.</param>
    /// <param name="httpContextAccessor">Optional HTTP context accessor.</param>
    public static void ConfigurePlatformLogger(
        LoggerConfiguration loggerConfiguration,
        string serviceName,
        string environmentName,
        IConfiguration configuration,
        PlatformLoggingOptions loggingOptions,
        IHttpContextAccessor? httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(loggerConfiguration);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(loggingOptions);

        loggerConfiguration
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .ReadFrom.Configuration(configuration)
            .Destructure.With<RedactingDestructuringPolicy>()
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithThreadId()
            .Enrich.With(new PlatformIdentityAndTraceEnricher(serviceName, environmentName, httpContextAccessor))
            .Enrich.With(new RedactingLogEventEnricher());

        switch (loggingOptions.SinkFormat)
        {
            case LogSinkFormat.CompactJson:
                loggerConfiguration.WriteTo.Console(new RenderedCompactJsonFormatter());
                break;
            case LogSinkFormat.RollingFile:
                loggerConfiguration.WriteTo.File(
                    new RenderedCompactJsonFormatter(),
                    loggingOptions.RollingFilePath,
                    rollingInterval: Serilog.RollingInterval.Day,
                    retainedFileCountLimit: Math.Max(1, loggingOptions.RetainedFileCountLimit));
                break;
            default:
                loggerConfiguration.WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {ServiceName} {Environment} {CorrelationId} {TraceId} {UserId} {Message:lj}{NewLine}{Exception}");
                break;
        }
    }

    /// <summary>
    /// Maps the opt-in internal Prometheus <c>/metrics</c> endpoint strictly when
    /// <see cref="PlatformMetricsOptions.ExposeInternalScrapeEndpoint"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="app">Built web application.</param>
    /// <param name="mapScrapeEndpoint">Optional endpoint-mapping delegate invoked only when <see cref="PlatformMetricsOptions.ExposeInternalScrapeEndpoint"/> is <see langword="true"/>.</param>
    /// <returns>The web application for chaining.</returns>
    public static WebApplication MapPlatformMetricsEndpoint(
        this WebApplication app,
        Func<IEndpointRouteBuilder, string, IEndpointConventionBuilder>? mapScrapeEndpoint = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        var opts = app.Services.GetRequiredService<IOptions<PlatformMetricsOptions>>().Value;
        if (!opts.ExposeInternalScrapeEndpoint)
        {
            return app;
        }

        if (mapScrapeEndpoint is null)
        {
            throw new InvalidOperationException(
                "Observability:Metrics:ExposeInternalScrapeEndpoint is enabled, but mapScrapeEndpoint was null. " +
                "Register a metrics exporter via PlatformHostProfile.ConfigureMetrics and pass a scrape endpoint callback " +
                "(for example: (endpoints, path) => endpoints.MapPrometheusScrapingEndpoint(path)).");
        }

        var convention = mapScrapeEndpoint(app, "/metrics");
        if (opts.InternalScrapePort.HasValue)
        {
            convention.RequireHost($"*:{opts.InternalScrapePort.Value}");
        }

        if (!string.IsNullOrWhiteSpace(opts.ScrapeAuthorizationPolicy))
        {
            convention.RequireAuthorization(opts.ScrapeAuthorizationPolicy);
        }

        return app;
    }
}
