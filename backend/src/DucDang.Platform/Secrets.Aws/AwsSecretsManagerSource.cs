using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Microsoft.Extensions.DependencyInjection;
using DucDang.Platform.Hosting.Configuration;

namespace DucDang.Platform.Secrets.Aws;

/// <summary>
/// AWS Secrets Manager adapter implementing <see cref="IAsyncSecretVaultSource"/> for async pre-build
/// hydration and zero-downtime periodic key-ring rotation.
/// </summary>
/// <remarks>
/// Uses IAM role / IRSA default credential chain; zero static credentials embedded in code (Constitution VI.5).
/// </remarks>
public sealed class AwsSecretsManagerSource : IAsyncSecretVaultSource
{
    private readonly IAmazonSecretsManager _client;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes the AWS Secrets Manager source.</summary>
    /// <param name="client">AWS Secrets Manager SDK client.</param>
    /// <param name="timeProvider">Optional clock provider.</param>
    public AwsSecretsManagerSource(IAmazonSecretsManager client, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => "aws-secrets-manager";

    /// <inheritdoc />
    public async Task<CloudSecretValue?> FetchSecretAsync(string secretKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);
        var response = await _client.GetSecretValueAsync(new GetSecretValueRequest { SecretId = secretKey }, ct).ConfigureAwait(false);
        if (response.SecretString is null)
        {
            return null;
        }

        return new CloudSecretValue(
            response.SecretString,
            response.VersionId ?? "latest",
            _timeProvider.GetUtcNow());
    }
}

/// <summary>
/// DI registration helpers for <see cref="AwsSecretsManagerSource"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AwsSecretsManagerServiceCollectionExtensions
{
    /// <summary>Registers AWS Secrets Manager as an opt-in <see cref="IAsyncSecretVaultSource"/>.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformAwsSecretsManager(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAmazonSecretsManager>(_ => new AmazonSecretsManagerClient());
        services.AddSingleton<IAsyncSecretVaultSource, AwsSecretsManagerSource>();
        return services;
    }
}
