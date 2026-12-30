using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Hosting.Authentication;
using DucDang.Platform.Hosting.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Unified platform authentication setup for client Firebase JWTs.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AuthenticationExtensions
{
    /// <summary>Smart Auth Scheme constant.</summary>
    public const string SmartAuthScheme = "SmartAuth";

    /// <summary>
    /// Configures unified platform authentication across all microservices:
    /// - SmartAuth policy scheme routing Bearer tokens to <c>JwtBearer</c> (or <see cref="TestAuthenticationHandler"/> only when explicitly opted in by test fixtures).
    /// - Shared <see cref="IFirebaseJwksProvider"/> and <see cref="TokenValidationParameters"/> enforcing RS256 signature verification.
    /// - Fail-fast startup validation requiring <c>Firebase:ProjectId</c> outside automated-test environments.
    /// </summary>
    public static IServiceCollection AddPlatformAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // 1. Ambient identity & time
        services.AddHttpContextAccessor();
        services.TryAddScoped<ICurrentIdentity, CurrentIdentity>();
        services.TryAddSingleton(TimeProvider.System);

        // 2. Firebase JWT Bearer + shared JWKS provider
        services.AddOptions<KernelFirebaseAuthOptions>()
            .Bind(configuration.GetSection(KernelFirebaseAuthOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelFirebaseAuthOptions>>(sp =>
            new KernelFirebaseAuthOptionsValidator(sp.GetService<IHostEnvironment>() ?? environment));

        var firebaseSection = configuration.GetSection(KernelFirebaseAuthOptions.SectionName);
        var projectId = firebaseSection[nameof(KernelFirebaseAuthOptions.ProjectId)] ?? string.Empty;
        var authority = firebaseSection[nameof(KernelFirebaseAuthOptions.Authority)];
        var resolvedAuthority = !string.IsNullOrWhiteSpace(authority)
            ? authority.TrimEnd('/')
            : $"https://securetoken.google.com/{projectId}";

        var isTestEnv = KernelTestAuthMarker.IsTestEnvironment(environment);

        var tokenValidationParams = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateIssuer = true,
            ValidIssuer = resolvedAuthority,
            ValidateAudience = true,
            ValidAudience = projectId,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        services.TryAddSingleton(tokenValidationParams);
        services.TryAddSingleton<IFirebaseJwksProvider>(sp =>
            new FirebaseJwksProvider(
                sp.GetRequiredService<IOptions<KernelFirebaseAuthOptions>>(),
                sp.GetService<TimeProvider>(),
                sp.GetService<IHostEnvironment>() ?? environment));

        // 3. Authentication schemes: SmartAuth -> FailClosed (duplicate Authorization headers), TestAuth (only if marker + test env), or JwtBearer
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = SmartAuthScheme;
            options.DefaultChallengeScheme = SmartAuthScheme;
        })
        .AddPolicyScheme(SmartAuthScheme, SmartAuthScheme, options =>
        {
            options.ForwardDefaultSelector = context =>
            {
                var authValues = context.Request.Headers.Authorization;
                if (authValues.Count > 1)
                {
                    return RejectMultipleAuthHeadersHandler.SchemeName;
                }

                var authHeader = authValues.ToString();
                var env = context.RequestServices?.GetService<IHostEnvironment>() ?? environment;
                var marker = context.RequestServices?.GetService<KernelTestAuthMarker>();
                if (KernelTestAuthMarker.IsEnabled(env, marker)
                    && KernelTestAuthMarker.IsRecognizedTestBearerHeader(authHeader))
                {
                    return TestAuthenticationHandler.SchemeName;
                }

                return JwtBearerDefaults.AuthenticationScheme;
            };
        })
        .AddScheme<AuthenticationSchemeOptions, RejectMultipleAuthHeadersHandler>(
            RejectMultipleAuthHeadersHandler.SchemeName,
            _ => { })
        .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, _ => { });

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IFirebaseJwksProvider, IOptions<KernelFirebaseAuthOptions>>((jwtOptions, jwksProvider, fbOpts) =>
            {
                var fb = fbOpts.Value;
                var auth = fb.ResolveAuthority();
                jwtOptions.Authority = auth;
                jwtOptions.Audience = fb.ProjectId;
                jwtOptions.RequireHttpsMetadata = fb.RequireHttpsMetadata ?? !isTestEnv;
                jwtOptions.ConfigurationManager = jwksProvider.ConfigurationManager;
                jwtOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ValidateIssuer = true,
                    ValidIssuer = auth,
                    ValidateAudience = true,
                    ValidAudience = fb.ProjectId,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        // 5. Local token validator sharing the host's JWKS provider
        services.TryAddSingleton<IFirebaseTokenValidator>(sp =>
            new FirebaseTokenValidator(
                sp.GetService<TokenValidationParameters>(),
                sp.GetService<Microsoft.Extensions.Logging.ILogger<FirebaseTokenValidator>>(),
                sp.GetService<IHostEnvironment>() ?? environment,
                sp.GetService<IFirebaseJwksProvider>(),
                sp.GetService<KernelTestAuthMarker>(),
                sp.GetService<IOptionsMonitor<KernelFirebaseAuthOptions>>()));

        return services;
    }

    /// <summary>Alias for <see cref="AddKernelTestAuthentication"/> using canonical Platform naming.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="environment">Optional hosting environment.</param>
    /// <returns>The updated <paramref name="services"/>.</returns>
    public static IServiceCollection AddPlatformTestAuthentication(
        this IServiceCollection services,
        IHostEnvironment? environment = null) =>
        services.AddKernelTestAuthentication(environment);

    /// <summary>
    /// Explicitly enables <see cref="TestAuthenticationHandler"/> for automated test hosts.
    /// Throws <see cref="InvalidOperationException"/> if called outside <c>IntegrationTest</c> or <c>Testing</c>.
    /// </summary>
    public static IServiceCollection AddKernelTestAuthentication(
        this IServiceCollection services,
        IHostEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var knownEnv = environment ?? services
            .Select(d => d.ImplementationInstance)
            .OfType<IHostEnvironment>()
            .FirstOrDefault();

        if (knownEnv is not null && !KernelTestAuthMarker.IsTestEnvironment(knownEnv))
        {
            throw new InvalidOperationException(
                $"AddKernelTestAuthentication() cannot be called in environment '{knownEnv.EnvironmentName}'. Only 'IntegrationTest' and 'Testing' are allowed.");
        }

        services.TryAddSingleton<KernelTestAuthMarker>();
        if (services.Any(d => d.ServiceType == typeof(IValidateOptions<KernelTestAuthOptions>)))
        {
            return services;
        }
        services.AddOptions<KernelTestAuthOptions>().ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelTestAuthOptions>>(sp =>
            new KernelTestAuthOptionsValidator(sp.GetService<IHostEnvironment>() ?? knownEnv));

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName,
                _ => { });

        return services;
    }

    private sealed class KernelTestAuthOptions { }

    private sealed class KernelTestAuthOptionsValidator(IHostEnvironment? environment)
        : IValidateOptions<KernelTestAuthOptions>
    {
        public ValidateOptionsResult Validate(string? name, KernelTestAuthOptions options)
        {
            if (!KernelTestAuthMarker.IsTestEnvironment(environment))
            {
                return ValidateOptionsResult.Fail(
                    $"Test authentication cannot run in environment '{environment?.EnvironmentName ?? "<null>"}'.");
            }

            return ValidateOptionsResult.Success;
        }
    }

    private sealed class RejectMultipleAuthHeadersHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        Microsoft.Extensions.Logging.ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "FailClosedDualAuthorization";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.Fail("Multiple Authorization headers are not permitted."));
    }
}
