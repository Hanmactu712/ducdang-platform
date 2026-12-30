using System.Security.Cryptography;
using System.Text;

namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Generates RFC 4122 name-based UUIDv5 identifiers so identical logical names map to identical GUIDs across services.
/// </summary>
/// <remarks>
/// Deterministic only (never use for secrets or unpredictable tokens; SHA-1 is strictly mandated by RFC 4122 UUIDv5).
/// </remarks>
public static class DeterministicGuid
{
    /// <summary>Creates a deterministic RFC 4122 UUIDv5 identifier from a namespace GUID and UTF-8 name.</summary>
    /// <param name="namespaceId">Stable namespace GUID.</param>
    /// <param name="name">Non-null input name.</param>
    /// <returns>Deterministic UUIDv5 <see cref="Guid"/>.</returns>
    public static Guid Create(Guid namespaceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var namespaceBytes = namespaceId.ToByteArray();
        SwapByteOrder(namespaceBytes);

        var nameBytes = Encoding.UTF8.GetBytes(name);
        var buffer = new byte[namespaceBytes.Length + nameBytes.Length];
        Buffer.BlockCopy(namespaceBytes, 0, buffer, 0, namespaceBytes.Length);
        Buffer.BlockCopy(nameBytes, 0, buffer, namespaceBytes.Length, nameBytes.Length);

        // RFC 4122 §4.3 mandates SHA-1 strictly for deterministic name-based UUIDv5 derivation (non-cryptographic identity mapping).
        var hash = SHA1.HashData(buffer);

        var guidBytes = new byte[16];
        Buffer.BlockCopy(hash, 0, guidBytes, 0, 16);

        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | (5 << 4));
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);

        SwapByteOrder(guidBytes);
        return new Guid(guidBytes);
    }

    private static void SwapByteOrder(byte[] bytes)
    {
        (bytes[0], bytes[3]) = (bytes[3], bytes[0]);
        (bytes[1], bytes[2]) = (bytes[2], bytes[1]);
        (bytes[4], bytes[5]) = (bytes[5], bytes[4]);
        (bytes[6], bytes[7]) = (bytes[7], bytes[6]);
    }
}
