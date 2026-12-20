using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

/// <summary>
/// A command's client request id, which counts for one character or administrator account and one action only.
/// </summary>
/// <param name="Key">Names the saved first result.</param>
/// <param name="Fingerprint">Tells whether two requests with the same key have the same content.</param>
internal sealed record ClientRequest(string Key, string Fingerprint)
{
    public static ClientRequest Create<TContent>(Guid ownerId, string action, Guid requestId, TContent content) =>
        new(
            KeyOf(ownerId, action, requestId),
            Convert.ToHexStringLower(HMACSHA256.HashData(
                requestId.ToByteArray(),
                JsonSerializer.SerializeToUtf8Bytes(content))));

    public static string KeyOf(Guid ownerId, string action, Guid requestId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{ownerId:D}/{action}/{requestId:D}")));
}
