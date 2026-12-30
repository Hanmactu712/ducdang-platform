using System.Text;
using DucDang.Platform.Primitives.Application.Storage;

namespace DucDang.Platform.Hosting.Storage;

/// <summary>
/// Validation outcome returned by <see cref="ContentSignatureValidator"/>.
/// </summary>
/// <param name="IsValid">True when the leading content bytes satisfy policy.</param>
/// <param name="Reason">Safe diagnostic reason when invalid (zero payload bytes echoed).</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record ContentSignatureResult(bool IsValid, string? Reason = null)
{
    /// <summary>Successful signature validation result.</summary>
    public static ContentSignatureResult Valid() => new(true);

    /// <summary>Failed signature validation result.</summary>
    /// <param name="reason">Safe diagnostic reason.</param>
    /// <returns>Invalid result instance.</returns>
    public static ContentSignatureResult Invalid(string reason) => new(false, reason);
}

/// <summary>
/// Enforces two-tier streaming content-signature verification for binary/media, OpenXML, UTF-8 text/structured,
/// metadata-declared <c>.dat</c> artifacts, and untyped legacy <c>.dat</c> uploads.
/// </summary>
/// <remarks>
/// Blocks disguised Windows PE (<c>4D 5A</c>), ELF (<c>7F 45 4C 46</c>), Mach-O, and archive headers on text/structured files.
/// </remarks>
public static class ContentSignatureValidator
{
    private static readonly HashSet<string> s_textExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".json", ".jsonl", ".csv", ".html"
    };

    private static readonly Dictionary<string, string> s_contentTypeToExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/png"] = ".png",
        ["image/jpeg"] = ".jpeg",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif",
        ["application/pdf"] = ".pdf",
        ["audio/mpeg"] = ".mp3",
        ["audio/wav"] = ".wav",
        ["video/mp4"] = ".mp4",
        ["application/zip"] = ".zip",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = ".docx",
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = ".pptx",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = ".xlsx",
        ["text/plain"] = ".txt",
        ["text/markdown"] = ".md",
        ["text/html"] = ".html",
        ["text/csv"] = ".csv",
        ["application/json"] = ".json",
        ["application/x-ndjson"] = ".jsonl"
    };

    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Validates leading bytes against the logical key extension and optional declared metadata.</summary>
    /// <param name="logicalKey">Target storage logical key.</param>
    /// <param name="leadingBytes">Leading sample bytes (up to 64–512 bytes).</param>
    /// <param name="metadata">Optional declared MIME type / original extension for opaque <c>.dat</c> keys.</param>
    /// <returns>Validation result.</returns>
    public static ContentSignatureResult ValidateHeader(
        string logicalKey,
        ReadOnlySpan<byte> leadingBytes,
        FileWriteMetadata? metadata)
    {
        var ext = ResolveEffectiveExtension(logicalKey, metadata);

        if (string.Equals(ext, ".dat", StringComparison.OrdinalIgnoreCase))
        {
            return IsExecutableHeader(leadingBytes)
                ? ContentSignatureResult.Invalid("Executable binary signature is forbidden on untyped .dat uploads.")
                : ContentSignatureResult.Valid();
        }

        if (s_textExtensions.Contains(ext))
        {
            if (IsExecutableHeader(leadingBytes) || StartsWith(leadingBytes, [0x50, 0x4B, 0x03, 0x04]))
            {
                return ContentSignatureResult.Invalid($"Disguised binary/archive header rejected for text extension '{ext}'.");
            }

            if (leadingBytes.Length > 0 && !IsValidUtf8Prefix(leadingBytes))
            {
                return ContentSignatureResult.Invalid($"Invalid UTF-8 byte sequence for text extension '{ext}'.");
            }

            return ContentSignatureResult.Valid();
        }

        return ext.ToLowerInvariant() switch
        {
            ".png" => Matches(leadingBytes, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], ext),
            ".jpg" or ".jpeg" => Matches(leadingBytes, [0xFF, 0xD8, 0xFF], ext),
            ".gif" => StartsWith(leadingBytes, [0x47, 0x49, 0x46, 0x38]) ? ContentSignatureResult.Valid() : ContentSignatureResult.Invalid("Invalid GIF magic bytes."),
            ".webp" => leadingBytes.Length >= 12 && StartsWith(leadingBytes, [0x52, 0x49, 0x46, 0x46]) && leadingBytes.Slice(8, 4).SequenceEqual("WEBP"u8)
                ? ContentSignatureResult.Valid()
                : ContentSignatureResult.Invalid("Invalid WEBP magic bytes."),
            ".pdf" => Matches(leadingBytes, [0x25, 0x50, 0x44, 0x46, 0x2D], ext),
            ".mp3" => StartsWith(leadingBytes, [0x49, 0x44, 0x33]) || (leadingBytes.Length >= 2 && leadingBytes[0] == 0xFF && (leadingBytes[1] & 0xE0) == 0xE0)
                ? ContentSignatureResult.Valid()
                : ContentSignatureResult.Invalid("Invalid MP3 magic bytes."),
            ".wav" => leadingBytes.Length >= 12 && StartsWith(leadingBytes, [0x52, 0x49, 0x46, 0x46]) && leadingBytes.Slice(8, 4).SequenceEqual("WAVE"u8)
                ? ContentSignatureResult.Valid()
                : ContentSignatureResult.Invalid("Invalid WAV magic bytes."),
            ".mp4" => leadingBytes.Length >= 8 && leadingBytes.Slice(4, 4).SequenceEqual("ftyp"u8)
                ? ContentSignatureResult.Valid()
                : ContentSignatureResult.Invalid("Invalid MP4 magic bytes."),
            ".zip" or ".docx" or ".pptx" or ".xlsx" => Matches(leadingBytes, [0x50, 0x4B, 0x03, 0x04], ext),
            _ => IsExecutableHeader(leadingBytes)
                ? ContentSignatureResult.Invalid("Executable binary signature rejected.")
                : ContentSignatureResult.Valid()
        };
    }

    private static string ResolveEffectiveExtension(string logicalKey, FileWriteMetadata? metadata)
    {
        var keyExt = Path.GetExtension(logicalKey);
        if (!string.Equals(keyExt, ".dat", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(keyExt))
        {
            return keyExt;
        }

        if (!string.IsNullOrWhiteSpace(metadata?.OriginalExtension))
        {
            return metadata.OriginalExtension.StartsWith('.') ? metadata.OriginalExtension : "." + metadata.OriginalExtension;
        }

        if (!string.IsNullOrWhiteSpace(metadata?.ContentType))
        {
            var normalized = metadata.ContentType.Split(';', 2)[0].Trim();
            if (s_contentTypeToExtension.TryGetValue(normalized, out var mapped))
            {
                return mapped;
            }
        }

        return keyExt;
    }

    private static ContentSignatureResult Matches(ReadOnlySpan<byte> data, ReadOnlySpan<byte> magic, string ext) =>
        StartsWith(data, magic)
            ? ContentSignatureResult.Valid()
            : ContentSignatureResult.Invalid($"Header bytes did not match expected signature for '{ext}'.");

    private static bool StartsWith(ReadOnlySpan<byte> data, ReadOnlySpan<byte> prefix) =>
        data.Length >= prefix.Length && data[..prefix.Length].SequenceEqual(prefix);

    private static bool IsExecutableHeader(ReadOnlySpan<byte> data) =>
        StartsWith(data, [0x4D, 0x5A]) // Windows PE (MZ)
        || StartsWith(data, [0x7F, 0x45, 0x4C, 0x46]) // Linux ELF
        || StartsWith(data, [0xFE, 0xED, 0xFA, 0xCE]) // Mach-O 32-bit
        || StartsWith(data, [0xFE, 0xED, 0xFA, 0xCF]) // Mach-O 64-bit
        || StartsWith(data, [0xCF, 0xFA, 0xED, 0xFE]) // Mach-O LE 64-bit
        || StartsWith(data, [0xCA, 0xFE, 0xBA, 0xBE]); // Mach-O universal / Java class

    private static bool IsValidUtf8Prefix(ReadOnlySpan<byte> data)
    {
        try
        {
            _ = s_strictUtf8.GetCharCount(data);
            return true;
        }
        catch (DecoderFallbackException)
        {
            // Retry trimming up to 3 trailing bytes in case the buffer cut mid-codepoint.
            for (var trim = 1; trim <= 3 && data.Length - trim > 0; trim++)
            {
                try
                {
                    _ = s_strictUtf8.GetCharCount(data[..^trim]);
                    return true;
                }
                catch (DecoderFallbackException)
                {
                }
            }

            return false;
        }
    }
}
