using System.Globalization;
using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal static class DatapadEncryptionGames
{
    private static readonly Guid StreamNamespace = new("c1f0a7d2-3b8e-4d5a-8a6f-92e47b10d3c8");

    /// <summary>The one stream of a character's game for an item at a version, so the game can be gone on with.</summary>
    public static Guid StreamId(Guid characterId, Guid openingId, Guid itemId, long version) =>
        NameBasedIds.Create(StreamNamespace,
            string.Create(CultureInfo.InvariantCulture, $"{characterId:D}/{openingId:D}/{itemId:D}/{version}"));
}
