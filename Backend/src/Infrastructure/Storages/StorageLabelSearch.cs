using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Reads a search typed as a Storage label, <c>#&lt;guid&gt;@&lt;network code&gt;</c>, or as the GUID alone with or
/// without the <c>#</c>, so a game master can tell whose account a player means (SPEC-39).
/// </summary>
internal static class StorageLabelSearch
{
    /// <returns>
    /// <see langword="null"/> when <paramref name="search"/> is not a label; otherwise the character whose Storage it
    /// names, or <see cref="Guid.Empty"/> when no Storage has that identifier on that network.
    /// </returns>
    public static async Task<Guid?> FindCharacterIdAsync(IQuerySession session, string? search,
        CancellationToken cancellationToken)
    {
        if (!TryParse(search, out var storageId, out var networkCode))
        {
            return null;
        }

        var storage = await session.Query<StorageDocument>()
            .Where(document => document.StorageId == storageId)
            .Select(document => new StorageKeys(document.StorageId, document.CharacterId, document.NetworkId))
            .FirstOrDefaultAsync(cancellationToken);
        if (storage is null)
        {
            return Guid.Empty;
        }

        if (networkCode is null)
        {
            return storage.CharacterId;
        }

        var network = await session.LoadAsync<NetworkDocument>(storage.NetworkId, cancellationToken);
        return string.Equals(network?.Code, networkCode, StringComparison.OrdinalIgnoreCase) ? storage.CharacterId : Guid.Empty;
    }

    private static bool TryParse(string? search, out Guid storageId, out string? networkCode)
    {
        var text = search?.Trim() ?? string.Empty;
        if (text.StartsWith('#'))
        {
            text = text[1..];
        }

        var at = text.IndexOf('@', StringComparison.Ordinal);
        networkCode = at < 0 ? null : text[(at + 1)..];
        return Guid.TryParse(at < 0 ? text : text[..at], out storageId) && networkCode is not "";
    }
}
