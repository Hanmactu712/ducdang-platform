using System.Security.Cryptography;
using System.Text;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Hosting.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Centralized versioned HMAC-SHA256 email lookup hash generator used strictly by
/// write and read services for privacy-preserving lookup hashing.
/// Supports active and retained key versions for zero-downtime key rotation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class HmacEmailLookupHashGenerator(
    IOptionsMonitor<EmailLookupKeyRingOptions> optionsMonitor,
    IHostEnvironment environment) : IEmailLookupHashGenerator
{
    private const string DevFallbackKey = "platform-dev-email-lookup-hmac-key-not-for-prod";

    /// <inheritdoc />
    public string CurrentKeyVersion
    {
        get
        {
            var version = optionsMonitor.CurrentValue.ActiveKeyVersion;
            return string.IsNullOrWhiteSpace(version) ? "v1" : version.Trim();
        }
    }

    /// <inheritdoc />
    public string? ComputeCurrentHash(string? rawEmail)
    {
        var normalized = NormalizeEmail(rawEmail);
        if (normalized is null)
        {
            return null;
        }

        var opts = optionsMonitor.CurrentValue;
        var version = CurrentKeyVersion;
        var secret = ResolveKeySecret(opts, version);
        return ComputeHash(version, secret, normalized);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ComputeAllCandidateHashes(string? rawEmail)
    {
        var normalized = NormalizeEmail(rawEmail);
        if (normalized is null)
        {
            return Array.Empty<string>();
        }

        var opts = optionsMonitor.CurrentValue;
        var results = new List<string>(Math.Max(1, opts.Keys.Count));
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (version, secret) in opts.Keys)
        {
            if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(secret))
            {
                continue;
            }

            var trimmedVersion = version.Trim();
            var hash = ComputeHash(trimmedVersion, secret, normalized);
            if (seen.Add(hash))
            {
                results.Add(hash);
            }
        }

        var activeVersion = CurrentKeyVersion;
        if (!opts.Keys.TryGetValue(activeVersion, out var activeSecret) || string.IsNullOrWhiteSpace(activeSecret))
        {
            var fallback = ResolveKeySecret(opts, activeVersion);
            var hash = ComputeHash(activeVersion, fallback, normalized);
            if (seen.Add(hash))
            {
                results.Add(hash);
            }
        }

        return results;
    }

    /// <inheritdoc />
    public bool NeedsRehash(string? existingHash)
    {
        if (string.IsNullOrWhiteSpace(existingHash))
        {
            return true;
        }

        return !existingHash.StartsWith($"{CurrentKeyVersion}:", StringComparison.Ordinal);
    }

    private string ResolveKeySecret(EmailLookupKeyRingOptions opts, string version)
    {
        if (opts.Keys.TryGetValue(version, out var secret) && !string.IsNullOrWhiteSpace(secret))
        {
            return secret;
        }

        if (!KernelSecretResolver.IsDevelopmentOrTest(environment))
        {
            throw new InvalidOperationException(
                $"Identity:EmailLookup:Keys:{version} is required in non-Development/Test environments.");
        }

        return DevFallbackKey;
    }

    private static string? NormalizeEmail(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return null;
        }

        return rawEmail.Trim().ToLowerInvariant();
    }

    private static string ComputeHash(string version, string secret, string normalizedEmail)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(normalizedEmail);
        var mac = HMACSHA256.HashData(keyBytes, payloadBytes);
        var encoded = Convert.ToBase64String(mac)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return $"{version}:{encoded}";
    }
}
