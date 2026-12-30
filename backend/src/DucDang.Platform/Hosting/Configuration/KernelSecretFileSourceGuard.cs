using System.Text.RegularExpressions;
using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Startup guard verifying that outside <c>Development</c>, <c>IntegrationTest</c>, and <c>Testing</c>,
/// no loaded JSON configuration file provider contains non-empty literal secrets or credential-bearing connection strings
/// (even if shadowed by environment variables). Domain-specific secret keys are supplied dynamically via
/// <see cref="IServiceSecretKeyProvider"/> (<c>FR-053-22</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static partial class KernelSecretFileSourceGuard
{
    private const string ConnectionStringsPrefix = "ConnectionStrings:";

    /// <summary>Canonical set of platform-level Kernel authentication keys treated as secrets.</summary>
    public static IReadOnlySet<string> DefaultRegisteredSecretKeys { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Combines Kernel default secret keys with service-registered <see cref="IServiceSecretKeyProvider"/> keys.</summary>
    public static IReadOnlySet<string> CollectRegisteredSecretKeys(IEnumerable<IServiceSecretKeyProvider>? providers)
    {
        var keys = new HashSet<string>(DefaultRegisteredSecretKeys, StringComparer.OrdinalIgnoreCase);
        if (providers is null)
        {
            return keys;
        }

        foreach (var provider in providers)
        {
            if (provider?.SecretKeys is null)
            {
                continue;
            }

            foreach (var key in provider.SecretKeys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    /// <summary>Validate No Literal Secrets In Json Providers.</summary>
    /// <param name="configRoot">config Root.</param>
    /// <param name="environment">environment.</param>
    /// <param name="secretProviders">secret Providers.</param>
    public static void ValidateNoLiteralSecretsInJsonProviders(
        IConfigurationRoot configRoot,
        IHostEnvironment environment,
        IEnumerable<IServiceSecretKeyProvider> secretProviders) =>
        ValidateNoLiteralSecretsInJsonProviders(
            configRoot,
            environment,
            CollectRegisteredSecretKeys(secretProviders));

    [GeneratedRegex(@"(?:Password|Pwd)\s*=\s*([^;\s]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex ConnectionPasswordPattern();

    [GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9+.\-]*://[^:@/\s]+:([^@/\s]+)@", RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex UriCredentialPattern();

    /// <summary>
    /// Inspects every loaded <see cref="JsonConfigurationProvider"/> outside Development/test environments
    /// and throws <see cref="OptionsValidationException"/> (without leaking any secret value) if any registered
    /// secret key has a non-empty, non-reference literal, or if any <c>ConnectionStrings:*</c> entry contains credentials.
    /// </summary>
    public static void ValidateNoLiteralSecretsInJsonProviders(
        IConfigurationRoot configRoot,
        IHostEnvironment environment,
        IReadOnlySet<string>? additionalSecretKeys = null)
    {
        ArgumentNullException.ThrowIfNull(configRoot);
        ArgumentNullException.ThrowIfNull(environment);

        if (KernelSecretResolver.IsDevelopmentOrTest(environment))
        {
            return;
        }

        var secretKeys = new HashSet<string>(DefaultRegisteredSecretKeys, StringComparer.OrdinalIgnoreCase);
        if (additionalSecretKeys is not null)
        {
            foreach (var key in additionalSecretKeys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    secretKeys.Add(key);
                }
            }
        }

        var violations = new List<string>();

        foreach (var jsonProvider in configRoot.Providers.OfType<JsonConfigurationProvider>())
        {
            var sourcePath = jsonProvider.Source.Path ?? "<json-source>";

            foreach (var secretKey in secretKeys)
            {
                if (jsonProvider.TryGet(secretKey, out var rawValue)
                    && !string.IsNullOrWhiteSpace(rawValue)
                    && !KernelSecretResolver.IsSecretReference(rawValue))
                {
                    violations.Add(
                        $"Literal secret for key '{secretKey}' is not allowed in JSON file '{sourcePath}' outside Development/test. Supply via environment variables or env:///secret:// reference.");
                }

                foreach (var childKey in EnumerateProviderKeys(jsonProvider, secretKey))
                {
                    if (jsonProvider.TryGet(childKey, out var childValue)
                        && !string.IsNullOrWhiteSpace(childValue)
                        && !KernelSecretResolver.IsSecretReference(childValue))
                    {
                        violations.Add(
                            $"Literal secret for key '{childKey}' is not allowed in JSON file '{sourcePath}' outside Development/test. Supply via environment variables or env:///secret:// reference.");
                    }
                }
            }

            foreach (var connKey in EnumerateProviderKeys(jsonProvider, "ConnectionStrings"))
            {
                if (!connKey.StartsWith(ConnectionStringsPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!jsonProvider.TryGet(connKey, out var rawConn)
                    || string.IsNullOrWhiteSpace(rawConn)
                    || KernelSecretResolver.IsSecretReference(rawConn))
                {
                    continue;
                }

                if (ContainsNonEmptyCredential(rawConn))
                {
                    violations.Add(
                        $"Credential-bearing connection string '{connKey}' is not allowed in JSON file '{sourcePath}' outside Development/test. Supply via environment variables or env:///secret:// reference.");
                }
            }
        }

        if (violations.Count > 0)
        {
            throw new OptionsValidationException(
                "KernelSecretFileSourceGuard",
                typeof(KernelSecretOptions),
                violations);
        }
    }

    private static bool ContainsNonEmptyCredential(string connectionString)
    {
        var kvMatch = ConnectionPasswordPattern().Match(connectionString);
        if (kvMatch.Success && !string.IsNullOrWhiteSpace(kvMatch.Groups[1].Value))
        {
            return true;
        }

        var uriMatch = UriCredentialPattern().Match(connectionString);
        return uriMatch.Success && !string.IsNullOrWhiteSpace(uriMatch.Groups[1].Value);
    }

    private static IEnumerable<string> EnumerateProviderKeys(IConfigurationProvider provider, string? parentPath)
    {
        var children = provider.GetChildKeys([], parentPath)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var child in children)
        {
            var fullKey = string.IsNullOrEmpty(parentPath)
                ? child
                : $"{parentPath}:{child}";

            yield return fullKey;

            foreach (var descendant in EnumerateProviderKeys(provider, fullKey))
            {
                yield return descendant;
            }
        }
    }
}
