using System.Security.Cryptography;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards;

internal static class AccessCodeStreams
{
    /// <summary>
    /// The access-code stream of one character at one event. The id is worked out from both identifiers, so two prints
    /// racing for the same character write the same stream and the event store keeps only the first.
    /// </summary>
    public static Guid StreamId(Guid eventId, Guid characterId)
    {
        Span<byte> identifiers = stackalloc byte[32];
        eventId.TryWriteBytes(identifiers[..16]);
        characterId.TryWriteBytes(identifiers[16..]);
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(identifiers, hash);
        return new Guid(hash[..16]);
    }
}
