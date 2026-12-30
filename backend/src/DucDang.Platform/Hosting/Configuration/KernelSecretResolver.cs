using System.Security.Cryptography;
using System.Text;
using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Options controlling secret reference resolution and optional local development fallbacks.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelSecretOptions
{
    /// <summary>
    /// When <c>true</c> in <c>Development</c>, <c>IntegrationTest</c>, or <c>Testing</c>,
    /// missing <c>env://</c> / <c>secret://</c> references produce a deterministic local-only fallback key.
    /// Ignored in <c>Staging</c> and <c>Production</c>.
    /// </summary>
    public bool AllowDevelopmentFallbacks { get; set; }

    /// <summary>
    /// Additional <see cref="ISecretSource"/> instances evaluated during <see cref="Microsoft.Extensions.Configuration.IConfiguration"/> construction.
    /// </summary>
    public List<ISecretSource> AdditionalSources { get; } = [];
}

/// <summary>
/// Resolves whole-value <c>env://</c> and <c>secret://</c> references across ordered <see cref="ISecretSource"/> providers.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IKernelSecretResolver
{
    /// <summary>
    /// Resolves <paramref name="rawValue"/> if it is a whole-value <c>env://</c> or <c>secret://</c> reference;
    /// otherwise returns <paramref name="rawValue"/> unmodified.
    /// </summary>
    string? Resolve(string? rawValue, string? settingKey = null);

    /// <summary>
    /// Resolves <paramref name="rawValue"/> and throws an <see cref="InvalidOperationException"/>
    /// naming <paramref name="settingKey"/> and the secret reference if no value can be resolved.
    /// </summary>
    string ResolveRequired(string? rawValue, string settingKey);
}

/// <summary>
/// Default <see cref="IKernelSecretResolver"/> evaluating registered <see cref="ISecretSource"/> instances
/// ordered by descending <see cref="ISecretSource.Priority"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelSecretResolver : IKernelSecretResolver
{
    /// <summary>Env Scheme constant.</summary>
    public const string EnvScheme = "env://";
    /// <summary>Secret Scheme constant.</summary>
    public const string SecretScheme = "secret://";

    private readonly IReadOnlyList<ISecretSource> _orderedSources;
    private readonly IHostEnvironment _environment;
    private readonly KernelSecretOptions _options;

    /// <summary>Kernel Secret Resolver.</summary>
    /// <param name="sources">sources.</param>
    /// <param name="environment">environment.</param>
    /// <param name="options">options.</param>
    public KernelSecretResolver(
        IEnumerable<ISecretSource> sources,
        IHostEnvironment environment,
        KernelSecretOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(environment);

        _environment = environment;
        _options = options ?? new KernelSecretOptions();
        _orderedSources = sources
            .OrderByDescending(s => s.Priority)
            .ToArray();
    }

    /// <summary>Returns <c>true</c> if <paramref name="value"/> is a whole-value <c>env://</c> or <c>secret://</c> reference.</summary>
    public static bool IsSecretReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.StartsWith(EnvScheme, StringComparison.OrdinalIgnoreCase)
            || value.StartsWith(SecretScheme, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public string? Resolve(string? rawValue, string? settingKey = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return rawValue;
        }

        if (!TryExtractSecretKey(rawValue, out var secretKey))
        {
            return rawValue;
        }

        if (string.IsNullOrWhiteSpace(secretKey))
        {
            var keyDesc = string.IsNullOrWhiteSpace(settingKey) ? "<unknown>" : settingKey;
            throw new InvalidOperationException($"Secret reference for setting '{keyDesc}' has an empty secret identifier.");
        }

        foreach (var source in _orderedSources)
        {
            if (source.TryGetSecret(secretKey, out var resolved) && !string.IsNullOrEmpty(resolved))
            {
                return resolved;
            }
        }

        if (_options.AllowDevelopmentFallbacks && IsDevelopmentOrTest(_environment))
        {
            var derived = SHA256.HashData(Encoding.UTF8.GetBytes($"platform-dev-secret:{secretKey}"));
            return Convert.ToBase64String(derived);
        }

        return null;
    }

    /// <inheritdoc />
    public string ResolveRequired(string? rawValue, string settingKey)
    {
        var resolved = Resolve(rawValue, settingKey);
        if (string.IsNullOrWhiteSpace(resolved))
        {
            var refDesc = TryExtractSecretKey(rawValue ?? string.Empty, out var sk) ? sk : "<literal>";
            throw new InvalidOperationException(
                $"Required secret for setting '{settingKey}' (reference '{refDesc}') could not be resolved.");
        }

        return resolved;
    }

    private static bool TryExtractSecretKey(string rawValue, out string secretKey)
    {
        if (rawValue.StartsWith(EnvScheme, StringComparison.OrdinalIgnoreCase))
        {
            secretKey = rawValue[EnvScheme.Length..].Trim();
            return true;
        }

        if (rawValue.StartsWith(SecretScheme, StringComparison.OrdinalIgnoreCase))
        {
            secretKey = rawValue[SecretScheme.Length..].Trim();
            return true;
        }

        secretKey = string.Empty;
        return false;
    }

    /// <summary>Returns <c>true</c> only under Development, IntegrationTest, or Testing host environments.</summary>
    public static bool IsDevelopmentOrTest(IHostEnvironment environment) =>
        environment.IsDevelopment()
        || environment.IsEnvironment("IntegrationTest")
        || environment.IsEnvironment("Testing");
}
