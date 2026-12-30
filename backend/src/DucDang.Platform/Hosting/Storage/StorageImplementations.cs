using DucDang.Platform.Primitives.Application.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Storage;

/// <summary>
/// Configuration options for pluggable streaming file storage backends.
/// </summary>
/// <remarks>
/// Configuration section: <c>Storage</c>.
/// Active objects live under <c>{Namespace}/active/{key}</c> and archived objects under <c>{Namespace}/archive/{key}</c>.
/// </remarks>
public sealed class PlatformFileStorageOptions
{
    /// <summary>Configuration section name (<c>Storage</c>).</summary>
    public const string SectionName = "Storage";

    /// <summary>Active provider name (<c>Local</c>, <c>S3</c>, or <c>Firebase</c>).</summary>
    public string Provider { get; set; } = "Local";

    /// <summary>Root directory for local filesystem storage.</summary>
    public string StorageRoot { get; set; } = string.Empty;

    /// <summary>Logical namespace prefix isolating objects per service.</summary>
    public string Namespace { get; set; } = "default";

    /// <summary>Maximum allowed upload size in bytes (default 25 MB).</summary>
    public long MaxFileSizeBytes { get; set; } = 26_214_400;
}

/// <summary>
/// Read-only bounded stream wrapper enforcing a fixed byte window without buffering the full file in memory.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class BoundedSubStream : Stream
{
    private readonly Stream _inner;
    private long _remaining;

    /// <summary>Wraps <paramref name="inner"/> exposing at most <paramref name="length"/> bytes.</summary>
    /// <param name="inner">Underlying readable stream positioned at range start.</param>
    /// <param name="length">Maximum bytes to expose.</param>
    public BoundedSubStream(Stream inner, long length)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        _inner = inner;
        _remaining = length;
    }

    /// <inheritdoc />
    public override bool CanRead => _inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_remaining <= 0)
        {
            return 0;
        }

        var read = _inner.Read(buffer, offset, (int)Math.Min(count, _remaining));
        _remaining -= read;
        return read;
    }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_remaining <= 0)
        {
            return 0;
        }

        var slice = buffer.Length > _remaining ? buffer[..(int)_remaining] : buffer;
        var read = await _inner.ReadAsync(slice, cancellationToken).ConfigureAwait(false);
        _remaining -= read;
        return read;
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsync().ConfigureAwait(false);
    }
}

/// <summary>
/// Single-pass local filesystem <see cref="IFileStorage"/> unified onto <c>{namespace}/active/{key}</c>
/// and <c>{namespace}/archive/{key}</c> with transparent dev/test fallback for legacy local paths.
/// </summary>
/// <remarks>
/// Enforces path traversal protection, leading magic-byte/UTF-8 signature checks before finalizing uploads,
/// bounded byte-range streaming reads, and crash-idempotent archive handling.
/// </remarks>
public sealed class LocalFileStorageBackend : IFileStorage
{
    private readonly PlatformFileStorageOptions _options;

    /// <summary>Initializes the local storage backend.</summary>
    /// <param name="options">Storage configuration options.</param>
    public LocalFileStorageBackend(IOptions<PlatformFileStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    /// <inheritdoc />
    public Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, CancellationToken ct = default) =>
        WriteAsync(logicalKey, content, metadata: null, ct);

    /// <inheritdoc />
    public async Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, FileWriteMetadata? metadata, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ValidateLogicalKey(logicalKey);

        var targetPath = ResolveActivePath(logicalKey);
        var dir = Path.GetDirectoryName(targetPath)!;
        Directory.CreateDirectory(dir);
        var tempPath = Path.Combine(dir, $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");

        long totalBytes = 0;
        var headerInspected = false;
        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    if (!headerInspected)
                    {
                        var sampleLen = Math.Min(read, 512);
                        var sig = ContentSignatureValidator.ValidateHeader(logicalKey, buffer.AsSpan(0, sampleLen), metadata);
                        if (!sig.IsValid)
                        {
                            throw new InvalidFileSignatureException(logicalKey, sig.Reason ?? "Invalid file signature.");
                        }

                        headerInspected = true;
                    }

                    totalBytes += read;
                    if (totalBytes > _options.MaxFileSizeBytes)
                    {
                        throw new FileSizeLimitExceededException(logicalKey, _options.MaxFileSizeBytes, totalBytes);
                    }

                    await fs.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                }

                await fs.FlushAsync(ct).ConfigureAwait(false);
            }

            File.Move(tempPath, targetPath, overwrite: true);
            return new FileWriteResult(logicalKey, totalBytes);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string logicalKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ValidateLogicalKey(logicalKey);

        var active = ResolveActivePath(logicalKey);
        if (File.Exists(active))
        {
            return Task.FromResult<Stream?>(new FileStream(active, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
        }

        // Legacy dev/test fallback: {namespace}/{key}
        var legacy = ResolveLegacyActivePath(logicalKey);
        if (File.Exists(legacy))
        {
            return Task.FromResult<Stream?>(new FileStream(legacy, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
        }

        return Task.FromResult<Stream?>(null);
    }

    /// <inheritdoc />
    public async Task<Stream?> OpenReadRangeAsync(string logicalKey, long offset, long? length = null, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (length is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Range length cannot be negative.");
        }

        var stream = await OpenReadAsync(logicalKey, ct).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        stream.Seek(offset, SeekOrigin.Begin);
        return length.HasValue ? new BoundedSubStream(stream, length.Value) : stream;
    }

    /// <inheritdoc />
    public Task<Stream?> OpenReadArchiveAsync(string logicalKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ValidateLogicalKey(logicalKey);

        var archive = ResolveArchivePath(logicalKey);
        if (File.Exists(archive))
        {
            return Task.FromResult<Stream?>(new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
        }

        // Legacy dev/test fallback: _archive/{namespace}/{key}
        var legacyArchive = ResolveLegacyArchivePath(logicalKey);
        if (File.Exists(legacyArchive))
        {
            return Task.FromResult<Stream?>(new FileStream(legacyArchive, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
        }

        return Task.FromResult<Stream?>(null);
    }

    /// <inheritdoc />
    public Task<FileArchiveStatus> ArchiveAsync(string logicalKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ValidateLogicalKey(logicalKey);

        var active = ResolveActivePath(logicalKey);
        var archive = ResolveArchivePath(logicalKey);

        var activeExists = File.Exists(active);
        var archiveExists = File.Exists(archive);

        // Crash-recovery dual presence: treat as AlreadyArchived and remove leftover active copy.
        if (activeExists && archiveExists)
        {
            File.Delete(active);
            return Task.FromResult(FileArchiveStatus.AlreadyArchived);
        }

        if (activeExists)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archive)!);
            File.Copy(active, archive, overwrite: true);
            File.Delete(active);
            return Task.FromResult(FileArchiveStatus.Archived);
        }

        return Task.FromResult(archiveExists ? FileArchiveStatus.AlreadyArchived : FileArchiveStatus.NotFound);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(string logicalKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ValidateLogicalKey(logicalKey);

        var deleted = false;
        foreach (var path in new[] { ResolveActivePath(logicalKey), ResolveArchivePath(logicalKey), ResolveLegacyActivePath(logicalKey), ResolveLegacyArchivePath(logicalKey) })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                deleted = true;
            }
        }

        return Task.FromResult(deleted);
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string logicalKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ValidateLogicalKey(logicalKey);
        return Task.FromResult(File.Exists(ResolveActivePath(logicalKey)) || File.Exists(ResolveLegacyActivePath(logicalKey)));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<StoredFileMetadata>> ListAsync(string? prefix = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var activeRoot = GetRootFor(Path.Combine(_options.Namespace, "active"));
        if (!Directory.Exists(activeRoot))
        {
            return Task.FromResult<IReadOnlyList<StoredFileMetadata>>([]);
        }

        var normalizedPrefix = string.IsNullOrWhiteSpace(prefix) ? null : prefix.Trim().TrimStart('/');
        var list = new List<StoredFileMetadata>();
        foreach (var file in Directory.EnumerateFiles(activeRoot, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(activeRoot, file).Replace('\\', '/');
            if (Path.GetFileName(file).StartsWith('.') && file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (normalizedPrefix is not null && !rel.StartsWith(normalizedPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var info = new FileInfo(file);
            list.Add(new StoredFileMetadata(rel, info.Length, info.LastWriteTimeUtc, IsArchived: false));
        }

        return Task.FromResult<IReadOnlyList<StoredFileMetadata>>(list);
    }

    private string GetStorageRoot() =>
        Path.GetFullPath(string.IsNullOrWhiteSpace(_options.StorageRoot)
            ? Path.Combine(Path.GetTempPath(), "platform-storage")
            : _options.StorageRoot);

    private string GetRootFor(string relativeSubPath) => Path.GetFullPath(Path.Combine(GetStorageRoot(), relativeSubPath));

    private string ResolveActivePath(string logicalKey) => ResolveSafePath(GetRootFor(Path.Combine(_options.Namespace, "active")), logicalKey);
    private string ResolveArchivePath(string logicalKey) => ResolveSafePath(GetRootFor(Path.Combine(_options.Namespace, "archive")), logicalKey);
    private string ResolveLegacyActivePath(string logicalKey) => ResolveSafePath(GetRootFor(_options.Namespace), logicalKey);
    private string ResolveLegacyArchivePath(string logicalKey) => ResolveSafePath(GetRootFor(Path.Combine("_archive", _options.Namespace)), logicalKey);

    private static void ValidateLogicalKey(string logicalKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalKey);
        if (logicalKey.Contains("..", StringComparison.Ordinal) || logicalKey.StartsWith('/') || logicalKey.StartsWith('\\'))
        {
            throw new ArgumentException($"Unsafe logical key '{logicalKey}'.", nameof(logicalKey));
        }
    }

    private static string ResolveSafePath(string root, string logicalKey)
    {
        var fullRoot = Path.GetFullPath(root);
        var rootWithSep = fullRoot.EndsWith(Path.DirectorySeparatorChar) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
        var combined = Path.GetFullPath(Path.Combine(fullRoot, logicalKey.Replace('/', Path.DirectorySeparatorChar)));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!combined.StartsWith(rootWithSep, cmp))
        {
            throw new ArgumentException($"Logical key '{logicalKey}' escapes storage root.", nameof(logicalKey));
        }

        return combined;
    }
}

/// <summary>
/// DI extension binding the default local streaming file storage backend.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class PlatformStorageServiceCollectionExtensions
{
    /// <summary>Registers <see cref="PlatformFileStorageOptions"/> and the default <see cref="LocalFileStorageBackend"/>.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configure">Optional options configuration delegate.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPlatformStorage(
        this IServiceCollection services,
        Action<PlatformFileStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var builder = services.AddOptions<PlatformFileStorageOptions>();
        if (configure is not null)
        {
            builder.Configure(configure);
        }

        services.AddSingleton<IFileStorage, LocalFileStorageBackend>();
        return services;
    }
}
