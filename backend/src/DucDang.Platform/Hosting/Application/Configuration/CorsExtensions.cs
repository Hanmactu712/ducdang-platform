using DucDang.Platform.Hosting.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// CORS configuration options bound from the <c>"Cors"</c> section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelCorsOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "Cors";

    /// <summary>Explicitly allowed CORS origins. Must be non-empty and must not contain <c>"*"</c> outside Development/test.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>
/// Fail-fast validator rejecting empty or wildcard <c>Cors:AllowedOrigins</c> outside <c>Development</c>, <c>IntegrationTest</c>, and <c>Testing</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelCorsOptionsValidator(IHostEnvironment? environment = null)
    : IValidateOptions<KernelCorsOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelCorsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (environment is not null && KernelSecretResolver.IsDevelopmentOrTest(environment))
        {
            return ValidateOptionsResult.Success;
        }

        var origins = options.AllowedOrigins
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .ToArray();

        if (origins.Length == 0)
        {
            return ValidateOptionsResult.Fail(
                "Cors:AllowedOrigins must be explicitly configured outside Development/test environments.");
        }

        if (origins.Any(o => string.Equals(o.Trim(), "*", StringComparison.Ordinal)))
        {
            return ValidateOptionsResult.Fail(
                "Cors:AllowedOrigins must not contain wildcard '*' when AllowCredentials is enabled outside Development/test environments.");
        }

        foreach (var origin in origins)
        {
            var originCheck = RuntimeConfigValidators.ValidateAllowedOrigin(origin, isProduction: true);
            if (!originCheck.IsValid)
            {
                return ValidateOptionsResult.Fail(
                    $"Cors:AllowedOrigins entry '{origin}' is invalid: {originCheck.ErrorMessage}");
            }
        }

        return ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Registers platform CORS policy with environment-aware origin allow-listing and <c>Retry-After</c> header exposure.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class CorsExtensions
{
    /// <summary>Policy Name constant.</summary>
    public const string PolicyName = "PlatformCorsPolicy";

    /// <summary>Add Cors Configuration.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="environment">environment.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddCorsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<KernelCorsOptions>()
            .Bind(configuration.GetSection(KernelCorsOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelCorsOptions>>(sp =>
            new KernelCorsOptionsValidator(sp.GetService<IHostEnvironment>() ?? environment));

        var isDevOrTest = environment is not null && KernelSecretResolver.IsDevelopmentOrTest(environment);

        string[] ReadConfiguredOrigins() =>
            configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        void ConfigurePolicy(CorsPolicyBuilder builder)
        {
            builder.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrWhiteSpace(origin))
                {
                    return false;
                }

                var configuredOrigins = ReadConfiguredOrigins();
                if (isDevOrTest)
                {
                    if (configuredOrigins.Length == 0 || configuredOrigins.Contains("*", StringComparer.Ordinal))
                    {
                        return true;
                    }

                    if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                    {
                        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                            uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                            uri.Host.Equals("10.0.2.2", StringComparison.OrdinalIgnoreCase) ||
                            uri.Scheme.Equals("capacitor", StringComparison.OrdinalIgnoreCase) ||
                            uri.Scheme.Equals("ionic", StringComparison.OrdinalIgnoreCase) ||
                            uri.Scheme.Equals("app", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }

                return configuredOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase);
            })
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials()
            .WithExposedHeaders("Retry-After", "X-Correlation-Id", "Content-Disposition", "Location");
        }

        services.AddCors(options =>
        {
            options.AddDefaultPolicy(ConfigurePolicy);
            options.AddPolicy(PolicyName, ConfigurePolicy);
        });

        return services;
    }

    /// <summary>Use Cors Configuration.</summary>
    /// <param name="app">app.</param>
    /// <returns>Operation result.</returns>
    public static IApplicationBuilder UseCorsConfiguration(this IApplicationBuilder app) =>
        app.UseCors(PolicyName);
}
