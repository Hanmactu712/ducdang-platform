using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Options for Firebase JWT client authentication and shared JWKS caching.
/// Bound from the <c>"Firebase"</c> configuration section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelFirebaseAuthOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "Firebase";
    /// <summary>Min Refresh Interval Minutes constant.</summary>
    public const int MinRefreshIntervalMinutes = 5;
    /// <summary>Max Refresh Interval Minutes constant.</summary>
    public const int MaxRefreshIntervalMinutes = 1440;
    /// <summary>Min Max Stale Hours constant.</summary>
    public const int MinMaxStaleHours = 1;
    /// <summary>Max Max Stale Hours constant.</summary>
    public const int MaxMaxStaleHours = 168;

    /// <summary>Firebase Project ID used as JWT <c>aud</c> and issuer suffix. Required outside automated tests.</summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>Optional issuer authority override. Defaults to <c>https://securetoken.google.com/{ProjectId}</c>.</summary>
    public string? Authority { get; set; }

    /// <summary>Optional OIDC metadata address override.</summary>
    public string? MetadataAddress { get; set; }

    /// <summary>Whether HTTPS metadata is required for JWKS retrieval.</summary>
    public bool? RequireHttpsMetadata { get; set; }

    /// <summary>Automatic JWKS refresh interval in minutes (<c>5..1440</c>, default <c>60</c>).</summary>
    public int JwksCacheRefreshIntervalMinutes { get; set; } = 60;

    /// <summary>Maximum allowed age of cached JWKS signing keys during upstream outages (<c>1..168</c> hours, default <c>24</c>).</summary>
    public int JwksMaxStaleHours { get; set; } = 24;

    /// <summary>Returns the resolved issuer authority URI.</summary>
    public string ResolveAuthority() =>
        !string.IsNullOrWhiteSpace(Authority)
            ? Authority.TrimEnd('/')
            : $"https://securetoken.google.com/{ProjectId}";

    /// <summary>Returns the resolved OIDC metadata document URI.</summary>
    public string ResolveMetadataAddress() =>
        !string.IsNullOrWhiteSpace(MetadataAddress)
            ? MetadataAddress
            : $"{ResolveAuthority()}/.well-known/openid-configuration";
}

/// <summary>
/// Fail-fast startup validator for <see cref="KernelFirebaseAuthOptions"/>.
/// Rejects missing <c>Firebase:ProjectId</c> in <c>Development</c>, <c>Staging</c>, and <c>Production</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelFirebaseAuthOptionsValidator(IHostEnvironment? environment = null)
    : IValidateOptions<KernelFirebaseAuthOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelFirebaseAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        var isTestEnv = KernelTestAuthMarker.IsTestEnvironment(environment);

        if (!isTestEnv && string.IsNullOrWhiteSpace(options.ProjectId))
        {
            failures.Add("Firebase:ProjectId is required outside automated test environments (Development, Staging, Production must configure Firebase:ProjectId).");
        }

        if (options.JwksCacheRefreshIntervalMinutes < KernelFirebaseAuthOptions.MinRefreshIntervalMinutes ||
            options.JwksCacheRefreshIntervalMinutes > KernelFirebaseAuthOptions.MaxRefreshIntervalMinutes)
        {
            failures.Add($"Firebase:JwksCacheRefreshIntervalMinutes must be between {KernelFirebaseAuthOptions.MinRefreshIntervalMinutes} and {KernelFirebaseAuthOptions.MaxRefreshIntervalMinutes}.");
        }

        if (options.JwksMaxStaleHours < KernelFirebaseAuthOptions.MinMaxStaleHours ||
            options.JwksMaxStaleHours > KernelFirebaseAuthOptions.MaxMaxStaleHours)
        {
            failures.Add($"Firebase:JwksMaxStaleHours must be between {KernelFirebaseAuthOptions.MinMaxStaleHours} and {KernelFirebaseAuthOptions.MaxMaxStaleHours}.");
        }

        if (!isTestEnv && !string.IsNullOrWhiteSpace(options.MetadataAddress))
        {
            if (!Uri.TryCreate(options.MetadataAddress, UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add("Firebase:MetadataAddress must be a valid https:// URI outside automated test environments.");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
