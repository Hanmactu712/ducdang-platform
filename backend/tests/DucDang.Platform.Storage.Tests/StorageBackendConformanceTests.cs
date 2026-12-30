using System.Text;
using Microsoft.Extensions.Options;
using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Primitives.Application.Storage;

namespace DucDang.Platform.Storage.Tests;

/// <summary>
/// Verifies unified <c>{namespace}/active|archive/{key}</c> prefix layout, legacy local fallback,
/// byte-range streaming, and crash-idempotent archive cleanup on <see cref="LocalFileStorageBackend"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class StorageBackendConformanceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"platform-storage-test-{Guid.NewGuid():N}");

    [Fact]
    public async Task LocalBackend_UnifiesActiveArchivePrefixes_SupportsRangeReads_AndCrashIdempotentArchive()
    {
        var opts = Options.Create(new PlatformFileStorageOptions
        {
            StorageRoot = _root,
            Namespace = "artifacts",
            MaxFileSizeBytes = 1024 * 1024
        });
        var storage = new LocalFileStorageBackend(opts);

        var payload = Encoding.UTF8.GetBytes("0123456789ABCDEF");
        using (var ms = new MemoryStream(payload))
        {
            var res = await storage.WriteAsync("sub/doc.txt", ms, new FileWriteMetadata("text/plain", ".txt"));
            res.SizeBytes.Should().Be(payload.Length);
        }

        File.Exists(Path.Combine(_root, "artifacts", "active", "sub", "doc.txt")).Should().BeTrue();

        await using (var rangeStream = await storage.OpenReadRangeAsync("sub/doc.txt", offset: 4, length: 6))
        {
            rangeStream.Should().NotBeNull();
            using var reader = new StreamReader(rangeStream!);
            (await reader.ReadToEndAsync()).Should().Be("456789");
        }

        // Simulate crash leaving dual presence in active + archive
        var archiveFile = Path.Combine(_root, "artifacts", "archive", "sub", "doc.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(archiveFile)!);
        File.Copy(Path.Combine(_root, "artifacts", "active", "sub", "doc.txt"), archiveFile);

        var status = await storage.ArchiveAsync("sub/doc.txt");
        status.Should().Be(FileArchiveStatus.AlreadyArchived);
        File.Exists(Path.Combine(_root, "artifacts", "active", "sub", "doc.txt")).Should().BeFalse();
        File.Exists(archiveFile).Should().BeTrue();
    }

    [Fact]
    public async Task LocalBackend_RejectsDisguisedExecutable_WithoutWritingFile()
    {
        var opts = Options.Create(new PlatformFileStorageOptions
        {
            StorageRoot = _root,
            Namespace = "artifacts",
            MaxFileSizeBytes = 1024 * 1024
        });
        var storage = new LocalFileStorageBackend(opts);

        using var ms = new MemoryStream([0x4D, 0x5A, 0x90, 0x00, 0x03]);
        var act = () => storage.WriteAsync("fake.txt", ms, null);
        await act.Should().ThrowAsync<InvalidFileSignatureException>();
        File.Exists(Path.Combine(_root, "artifacts", "active", "fake.txt")).Should().BeFalse();
    }

    [Fact]
    public async Task LocalBackend_SupportsLegacyLocalFallbackReadAndDelete()
    {
        var legacyActive = Path.Combine(_root, "artifacts", "old.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyActive)!);
        await File.WriteAllTextAsync(legacyActive, "legacy-content");

        var opts = Options.Create(new PlatformFileStorageOptions
        {
            StorageRoot = _root,
            Namespace = "artifacts",
            MaxFileSizeBytes = 1024 * 1024
        });
        var storage = new LocalFileStorageBackend(opts);

        await using (var s = await storage.OpenReadAsync("old.txt"))
        {
            s.Should().NotBeNull();
            using var r = new StreamReader(s!);
            (await r.ReadToEndAsync()).Should().Be("legacy-content");
        }

        (await storage.DeleteAsync("old.txt")).Should().BeTrue();
        File.Exists(legacyActive).Should().BeFalse();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
