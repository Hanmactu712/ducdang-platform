using Google.Cloud.SecretManager.V1;
using Microsoft.Extensions.DependencyInjection;
using DucDang.Platform.Hosting.Configuration;

namespace DucDang.Platform.Secrets.Gcp;

/// <summary>
/// Google Cloud Secret Manager adapter implementing <see cref="IAsyncSecretVaultSource"/> for async pre-build
/// hydration and zero-downtime periodic key-ring rotation.
/// </summary>
/// <remarks>
/// Uses workload identity / Application Default Credentials; zero static credentials embedded in code (Constitution VI.5).
/// </remarks>
public sealed class GcpSecretManagerSource : IAsyncSecretVaultSource
{
    private readonly SecretManagerServiceClient _client;
    private readonly string _projectId;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes the GCP Secret Manager source.</summary>
    /// <param name="client">Secret Manager gRPC client.</param>
    /// <param name="projectId">GCP project ID hosting secrets.</param>
    /// <param name="timeProvider">Optional clock provider.</param>
    public GcpSecretManagerSource(SecretManagerServiceClient client, string projectId, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        _client = client;
        _projectId = projectId;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => "gcp-secret-manager";

    /// <inheritdoc />
    public async Task<CloudSecretValue?> FetchSecretAsync(string secretKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);
        var secretVersionName = new SecretVersionName(_projectId, secretKey, "latest");
        var response = await _client.AccessSecretVersionAsync(secretVersionName, ct).ConfigureAwait(false);
        return new CloudSecretValue(
            response.Payload.Data.ToStringUtf8(),
            response.Name,
            _timeProvider.GetUtcNow());
    }
}

/// <summary>
/// DI registration helpers for <see cref="GcpSecretManagerSource"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class GcpSecretManagerServiceCollectionExtensions
{
    /// <summary>Registers Google Cloud Secret Manager as an opt-in <see cref="IAsyncSecretVaultSource"/>.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="projectId">GCP project ID.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformGcpSecretManager(this IServiceCollection services, string projectId)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        services.AddSingleton(sp =>
            new GcpSecretManagerSource(
                SecretManagerServiceClient.Create(),
                projectId,
                sp.GetService<TimeProvider>()));
        services.AddSingleton<IAsyncSecretVaultSource>(sp => sp.GetRequiredService<GcpSecretManagerSource>());
        return services;
    }
}
