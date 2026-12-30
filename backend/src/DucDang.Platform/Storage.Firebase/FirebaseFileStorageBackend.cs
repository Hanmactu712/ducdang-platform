using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Primitives.Application.Storage;
using Google;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Storage.Firebase;

/// <summary>
/// Server-side Firebase Cloud Storage bucket API adapter implementing <see cref="IFileStorage"/>
/// with unified <c>{namespace}/active|archive/{key}</c> prefixes, signature checks, and crash-safe archival.
/// </summary>
/// <remarks>
/// Authenticates via workload identity / service-account Application Default Credentials.
/// </remarks>
public sealed class FirebaseFileStorageBackend : IFileStorage
{
    private readonly StorageClient _client;
    private readonly string _bucketName;
    private readonly PlatformFileStorageOptions _options;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes the Firebase Cloud Storage backend.</summary>
    /// <param name="client">Google Cloud Storage client.</param>
    /// <param name="bucketName">Firebase storage bucket name.</param>
    /// <param name="options">Storage namespace and size limit options.</param>
    /// <param name="timeProvider">Optional clock provider for metadata fallback timestamps.</param>
    public FirebaseFileStorageBackend(StorageClient client, string bucketName, IOptions<PlatformFileStorageOptions> options, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentNullException.ThrowIfNull(options);
        _client = client;
        _bucketName = bucketName;
        _options = options.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, CancellationToken ct = default) =>
        WriteAsync(logicalKey, content, metadata: null, ct);

    /// <inheritdoc />
    public async Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, FileWriteMetadata? metadata, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        var inspected = false;
        int read;
        while ((read = await content.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (!inspected)
            {
                var sig = ContentSignatureValidator.ValidateHeader(logicalKey, chunk.AsSpan(0, Math.Min(read, 512)), metadata);
                if (!sig.IsValid)
                {
                    throw new InvalidFileSignatureException(logicalKey, sig.Reason ?? "Invalid file signature.");
                }

                inspected = true;
            }

            total += read;
            if (total > _options.MaxFileSizeBytes)
            {
                throw new FileSizeLimitExceededException(logicalKey, _options.MaxFileSizeBytes, total);
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
        }

        buffer.Seek(0, SeekOrigin.Begin);
        await _client.UploadObjectAsync(
            _bucketName,
            BuildKey("active", logicalKey),
            metadata?.ContentType ?? "application/octet-stream",
            buffer,
            cancellationToken: ct).ConfigureAwait(false);
        return new FileWriteResult(logicalKey, total);
    }

    /// <inheritdoc />
    public async Task<Stream?> OpenReadAsync(string logicalKey, CancellationToken ct = default) =>
        await DownloadOrNullAsync(BuildKey("active", logicalKey), ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<Stream?> OpenReadArchiveAsync(string logicalKey, CancellationToken ct = default) =>
        await DownloadOrNullAsync(BuildKey("archive", logicalKey), ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<FileArchiveStatus> ArchiveAsync(string logicalKey, CancellationToken ct = default)
    {
        var activeKey = BuildKey("active", logicalKey);
        var archiveKey = BuildKey("archive", logicalKey);
        var activeExists = await ObjectExistsAsync(activeKey, ct).ConfigureAwait(false);
        var archiveExists = await ObjectExistsAsync(archiveKey, ct).ConfigureAwait(false);

        if (activeExists && archiveExists)
        {
            await _client.DeleteObjectAsync(_bucketName, activeKey, cancellationToken: ct).ConfigureAwait(false);
            return FileArchiveStatus.AlreadyArchived;
        }

        if (activeExists)
        {
            await _client.CopyObjectAsync(_bucketName, activeKey, _bucketName, archiveKey, cancellationToken: ct).ConfigureAwait(false);
            await _client.DeleteObjectAsync(_bucketName, activeKey, cancellationToken: ct).ConfigureAwait(false);
            return FileArchiveStatus.Archived;
        }

        return archiveExists ? FileArchiveStatus.AlreadyArchived : FileArchiveStatus.NotFound;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(string logicalKey, CancellationToken ct = default)
    {
        var deleted = false;
        foreach (var tier in new[] { "active", "archive" })
        {
            var key = BuildKey(tier, logicalKey);
            if (await ObjectExistsAsync(key, ct).ConfigureAwait(false))
            {
                await _client.DeleteObjectAsync(_bucketName, key, cancellationToken: ct).ConfigureAwait(false);
                deleted = true;
            }
        }

        return deleted;
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string logicalKey, CancellationToken ct = default) =>
        ObjectExistsAsync(BuildKey("active", logicalKey), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredFileMetadata>> ListAsync(string? prefix = null, CancellationToken ct = default)
    {
        var basePrefix = $"{_options.Namespace.Trim('/')}/active/";
        var fullPrefix = string.IsNullOrWhiteSpace(prefix) ? basePrefix : basePrefix + prefix.TrimStart('/');
        var list = new List<StoredFileMetadata>();
        await foreach (var obj in _client.ListObjectsAsync(_bucketName, fullPrefix).WithCancellation(ct).ConfigureAwait(false))
        {
            list.Add(new StoredFileMetadata(
                obj.Name[basePrefix.Length..],
                (long)(obj.Size ?? 0),
                obj.UpdatedDateTimeOffset ?? _timeProvider.GetUtcNow(),
                IsArchived: false));
        }

        return list;
    }

    private string BuildKey(string tier, string logicalKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalKey);
        if (logicalKey.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Unsafe logical key '{logicalKey}'.", nameof(logicalKey));
        }

        return $"{_options.Namespace.Trim('/')}/{tier}/{logicalKey.TrimStart('/')}";
    }

    private async Task<bool> ObjectExistsAsync(string key, CancellationToken ct)
    {
        try
        {
            await _client.GetObjectAsync(_bucketName, key, cancellationToken: ct).ConfigureAwait(false);
            return true;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task<Stream?> DownloadOrNullAsync(string key, CancellationToken ct)
    {
        var ms = new MemoryStream();
        try
        {
            await _client.DownloadObjectAsync(_bucketName, key, ms, cancellationToken: ct).ConfigureAwait(false);
            ms.Seek(0, SeekOrigin.Begin);
            return ms;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            await ms.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }
}

/// <summary>
/// DI registration helpers for <see cref="FirebaseFileStorageBackend"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class FirebaseStorageServiceCollectionExtensions
{
    /// <summary>Registers Firebase Cloud Storage as the active <see cref="IFileStorage"/> backend.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="bucketName">Target Firebase storage bucket name.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformFirebaseStorage(this IServiceCollection services, string bucketName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        services.AddSingleton(_ => StorageClient.Create());
        services.AddSingleton<IFileStorage>(sp =>
            new FirebaseFileStorageBackend(
                sp.GetRequiredService<StorageClient>(),
                bucketName,
                sp.GetRequiredService<IOptions<PlatformFileStorageOptions>>()));
        return services;
    }
}
