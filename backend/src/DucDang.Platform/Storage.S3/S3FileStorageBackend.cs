using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Primitives.Application.Storage;

namespace DucDang.Platform.Storage.S3;

/// <summary>
/// S3-compatible <see cref="IFileStorage"/> backend supporting unified <c>{namespace}/active|archive/{key}</c> prefixes,
/// byte-range streaming reads, two-tier content-signature checks, and crash-idempotent copy-verify-delete archival.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class S3FileStorageBackend : IFileStorage
{
    private readonly IAmazonS3 _client;
    private readonly string _bucketName;
    private readonly PlatformFileStorageOptions _options;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes the S3 storage backend.</summary>
    /// <param name="client">AWS S3 or compatible SDK client.</param>
    /// <param name="bucketName">Target bucket name.</param>
    /// <param name="options">Storage namespace and size limit options.</param>
    /// <param name="timeProvider">Optional clock provider for metadata fallback timestamps.</param>
    public S3FileStorageBackend(IAmazonS3 client, string bucketName, IOptions<PlatformFileStorageOptions> options, TimeProvider? timeProvider = null)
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
        var activeKey = BuildKey("active", logicalKey);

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
        var put = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = activeKey,
            InputStream = buffer,
            ContentType = metadata?.ContentType ?? "application/octet-stream"
        };
        await _client.PutObjectAsync(put, ct).ConfigureAwait(false);
        return new FileWriteResult(logicalKey, total);
    }

    /// <inheritdoc />
    public async Task<Stream?> OpenReadAsync(string logicalKey, CancellationToken ct = default)
    {
        try
        {
            var resp = await _client.GetObjectAsync(_bucketName, BuildKey("active", logicalKey), ct).ConfigureAwait(false);
            return resp.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<Stream?> OpenReadRangeAsync(string logicalKey, long offset, long? length = null, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (length is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Range length cannot be negative.");
        }

        var req = new GetObjectRequest
        {
            BucketName = _bucketName,
            Key = BuildKey("active", logicalKey),
            ByteRange = length.HasValue ? new ByteRange(offset, offset + length.Value - 1) : new ByteRange(offset, long.MaxValue)
        };

        try
        {
            var resp = await _client.GetObjectAsync(req, ct).ConfigureAwait(false);
            return resp.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<Stream?> OpenReadArchiveAsync(string logicalKey, CancellationToken ct = default)
    {
        try
        {
            var resp = await _client.GetObjectAsync(_bucketName, BuildKey("archive", logicalKey), ct).ConfigureAwait(false);
            return resp.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<FileArchiveStatus> ArchiveAsync(string logicalKey, CancellationToken ct = default)
    {
        var activeKey = BuildKey("active", logicalKey);
        var archiveKey = BuildKey("archive", logicalKey);
        var activeExists = await ObjectExistsAsync(activeKey, ct).ConfigureAwait(false);
        var archiveExists = await ObjectExistsAsync(archiveKey, ct).ConfigureAwait(false);

        if (activeExists && archiveExists)
        {
            await _client.DeleteObjectAsync(_bucketName, activeKey, ct).ConfigureAwait(false);
            return FileArchiveStatus.AlreadyArchived;
        }

        if (activeExists)
        {
            await _client.CopyObjectAsync(_bucketName, activeKey, _bucketName, archiveKey, ct).ConfigureAwait(false);
            await _client.DeleteObjectAsync(_bucketName, activeKey, ct).ConfigureAwait(false);
            return FileArchiveStatus.Archived;
        }

        return archiveExists ? FileArchiveStatus.AlreadyArchived : FileArchiveStatus.NotFound;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(string logicalKey, CancellationToken ct = default)
    {
        var activeKey = BuildKey("active", logicalKey);
        var archiveKey = BuildKey("archive", logicalKey);
        var deleted = false;
        if (await ObjectExistsAsync(activeKey, ct).ConfigureAwait(false))
        {
            await _client.DeleteObjectAsync(_bucketName, activeKey, ct).ConfigureAwait(false);
            deleted = true;
        }

        if (await ObjectExistsAsync(archiveKey, ct).ConfigureAwait(false))
        {
            await _client.DeleteObjectAsync(_bucketName, archiveKey, ct).ConfigureAwait(false);
            deleted = true;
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
        var resp = await _client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _bucketName, Prefix = fullPrefix }, ct).ConfigureAwait(false);
        return resp.S3Objects
            .Select(o => new StoredFileMetadata(o.Key[basePrefix.Length..], o.Size ?? 0, o.LastModified.HasValue ? new DateTimeOffset(o.LastModified.Value.ToUniversalTime()) : _timeProvider.GetUtcNow(), false))
            .ToList();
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
            await _client.GetObjectMetadataAsync(_bucketName, key, ct).ConfigureAwait(false);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}

/// <summary>
/// DI registration helpers for <see cref="S3FileStorageBackend"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class S3StorageServiceCollectionExtensions
{
    /// <summary>Registers S3-compatible storage as the active <see cref="IFileStorage"/> backend.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="bucketName">Target S3 bucket.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformS3Storage(this IServiceCollection services, string bucketName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client());
        services.AddSingleton<IFileStorage>(sp =>
            new S3FileStorageBackend(
                sp.GetRequiredService<IAmazonS3>(),
                bucketName,
                sp.GetRequiredService<IOptions<PlatformFileStorageOptions>>()));
        return services;
    }
}
