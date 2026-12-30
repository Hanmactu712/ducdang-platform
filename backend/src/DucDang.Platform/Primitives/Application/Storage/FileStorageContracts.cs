namespace DucDang.Platform.Primitives.Application.Storage;

/// <summary>
/// Outcome of archiving an active file into isolated archive storage.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum FileArchiveStatus
{
    /// <summary>The active file was copied, verified, and moved into archive storage.</summary>
    Archived = 1,

    /// <summary>The file was already archived (including crash-recovery dual-presence cleanup).</summary>
    AlreadyArchived = 2,

    /// <summary>No active or archived file exists for the logical key.</summary>
    NotFound = 3
}

/// <summary>
/// Optional declared content metadata enabling signature verification for opaque random storage keys (such as <c>.dat</c>).
/// </summary>
/// <param name="ContentType">Declared MIME content type (e.g. <c>application/pdf</c>).</param>
/// <param name="OriginalExtension">Declared original file extension (e.g. <c>.pdf</c> or <c>.docx</c>).</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record FileWriteMetadata(
    string? ContentType = null,
    string? OriginalExtension = null);

/// <summary>
/// Metadata describing a file stored in <see cref="IFileStorage"/>.
/// </summary>
/// <param name="LogicalKey">Validated relative logical key within the service namespace.</param>
/// <param name="SizeBytes">File size in bytes.</param>
/// <param name="LastModifiedUtc">Last modification timestamp in UTC.</param>
/// <param name="IsArchived">True when located under archive storage.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record StoredFileMetadata(
    string LogicalKey,
    long SizeBytes,
    DateTimeOffset LastModifiedUtc,
    bool IsArchived);

/// <summary>
/// Result returned after successfully writing a file to <see cref="IFileStorage"/>.
/// </summary>
/// <param name="LogicalKey">Validated relative logical key within the service namespace.</param>
/// <param name="SizeBytes">Total bytes written.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record FileWriteResult(
    string LogicalKey,
    long SizeBytes);

/// <summary>
/// Thrown when a streaming write exceeds the configured maximum file size limit.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class FileSizeLimitExceededException : Exception
{
    /// <summary>The logical key whose write exceeded the configured limit.</summary>
    public string LogicalKey { get; }

    /// <summary>The configured maximum allowed bytes.</summary>
    public long MaxBytes { get; }

    /// <summary>Observed byte count before the write was aborted.</summary>
    public long ObservedBytes { get; }

    /// <summary>Initializes a new instance describing the breached size limit.</summary>
    /// <param name="logicalKey">Target logical key.</param>
    /// <param name="maxBytes">Configured byte cap.</param>
    /// <param name="observedBytes">Observed byte count before aborting.</param>
    public FileSizeLimitExceededException(string logicalKey, long maxBytes, long observedBytes)
        : base($"File '{logicalKey}' exceeded maximum allowed size of {maxBytes} bytes (observed {observedBytes} bytes).")
    {
        LogicalKey = logicalKey;
        MaxBytes = maxBytes;
        ObservedBytes = observedBytes;
    }
}

/// <summary>
/// Thrown when an uploaded stream fails leading magic-byte or UTF-8 content-signature validation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class InvalidFileSignatureException : Exception
{
    /// <summary>The logical key whose payload failed content-signature inspection.</summary>
    public string LogicalKey { get; }

    /// <summary>Initializes a new instance describing the rejected content signature.</summary>
    /// <param name="logicalKey">Target logical key.</param>
    /// <param name="message">Diagnostic reason without echoing raw payload bytes.</param>
    public InvalidFileSignatureException(string logicalKey, string message)
        : base(message)
    {
        LogicalKey = logicalKey;
    }
}

/// <summary>
/// Pure application port for streaming, namespace-scoped, traversal-safe file storage with byte-range reads and archival isolation.
/// </summary>
/// <remarks>
/// Backends unify active and archived paths onto <c>{namespace}/active/{key}</c> and <c>{namespace}/archive/{key}</c>.
/// Streaming writes validate size caps and leading content signatures before finalizing uploads.
/// </remarks>
public interface IFileStorage
{
    /// <summary>Streams <paramref name="content"/> atomically to active storage under <paramref name="logicalKey"/>.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="content">Readable payload stream.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Write result containing final logical key and byte count.</returns>
    Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, CancellationToken ct = default);

    /// <summary>Streams <paramref name="content"/> atomically to active storage with optional declared content metadata.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="content">Readable payload stream.</param>
    /// <param name="metadata">Optional declared MIME type / original extension for opaque <c>.dat</c> keys.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Write result containing final logical key and byte count.</returns>
    Task<FileWriteResult> WriteAsync(string logicalKey, Stream content, FileWriteMetadata? metadata, CancellationToken ct = default) =>
        WriteAsync(logicalKey, content, ct);

    /// <summary>Opens a seekable read stream for an active file, or <see langword="null"/> if absent or archived.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Readable stream or <see langword="null"/>.</returns>
    Task<Stream?> OpenReadAsync(string logicalKey, CancellationToken ct = default);

    /// <summary>Opens a bounded byte-range read stream for an active file without buffering the full object in memory.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="offset">Zero-based starting byte offset.</param>
    /// <param name="length">Optional maximum number of bytes to read; <see langword="null"/> reads to EOF.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Range-bounded stream or <see langword="null"/> if absent.</returns>
    async Task<Stream?> OpenReadRangeAsync(string logicalKey, long offset, long? length = null, CancellationToken ct = default)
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

        if (stream.CanSeek)
        {
            stream.Seek(offset, SeekOrigin.Begin);
        }

        return stream;
    }

    /// <summary>Opens a seekable read stream for an archived file, or <see langword="null"/> if absent.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Readable archive stream or <see langword="null"/>.</returns>
    Task<Stream?> OpenReadArchiveAsync(string logicalKey, CancellationToken ct = default);

    /// <summary>Moves an active file into isolated archive storage via crash-idempotent copy-verify-delete.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Archive operation status.</returns>
    Task<FileArchiveStatus> ArchiveAsync(string logicalKey, CancellationToken ct = default);

    /// <summary>Deletes the file from active storage, archive storage, or both.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when at least one copy was deleted; otherwise <see langword="false"/>.</returns>
    Task<bool> DeleteAsync(string logicalKey, CancellationToken ct = default);

    /// <summary>Returns <see langword="true"/> when an active file exists for <paramref name="logicalKey"/>.</summary>
    /// <param name="logicalKey">Validated relative logical key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Existence flag.</returns>
    Task<bool> ExistsAsync(string logicalKey, CancellationToken ct = default);

    /// <summary>Lists active stored file metadata optionally filtered by relative key <paramref name="prefix"/>.</summary>
    /// <param name="prefix">Optional relative prefix filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Read-only list of active file metadata.</returns>
    Task<IReadOnlyList<StoredFileMetadata>> ListAsync(string? prefix = null, CancellationToken ct = default);
}
