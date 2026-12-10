using System.Security.Cryptography;
using System.Text;

namespace SciFiLarpNetwork.Backend.Domain.EventPrints;

/// <summary>
/// Identifiers made from other identifiers, as RFC 9562 version 5 (name-based, SHA-1) UUIDs, so the same inputs always
/// give the same identifier and no lookup table is needed.
/// </summary>
public static class EventPrintIds
{
    private static readonly Guid PrintListNamespace = new("5b0e2f4c-6a0d-4d8e-9d3c-1f7a2b6e8c41");

    /// <summary>The stream of an event's print list.</summary>
    public static Guid PrintList(Guid eventId) => NameBased(PrintListNamespace, eventId.ToString("D"));

    /// <summary>The print of one part of one group in a print run, so sending the part again finds the same print.</summary>
    public static Guid Print(Guid runId, EventPrintGroup group, int part) =>
        NameBased(runId, FormattableString.Invariant($"{group}/{part}"));

    private static Guid NameBased(Guid namespaceId, string name)
    {
        var namespaceBytes = namespaceId.ToByteArray(bigEndian: true);
        var nameBytes = Encoding.UTF8.GetBytes(name);
#pragma warning disable CA5350 // RFC 9562 defines version 5 with SHA-1; the identifier is not a security boundary.
        var hash = SHA1.HashData([.. namespaceBytes, .. nameBytes]); // NOSONAR S4790: RFC 9562 version 5 UUIDs require SHA-1; the identifier is not a security boundary
#pragma warning restore CA5350
        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
