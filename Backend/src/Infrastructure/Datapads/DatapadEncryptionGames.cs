using System.Globalization;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal static class DatapadEncryptionGames
{
    private static readonly Guid StreamNamespace = new("c1f0a7d2-3b8e-4d5a-8a6f-92e47b10d3c8");

    /// <summary>
    /// The one stream of a character's game for an item at a version. It lasts for their session, so the game goes on after
    /// the datapad is opened again.
    /// </summary>
    public static Guid StreamId(DatapadReader reader, Guid itemId, long version) =>
        NameBasedIds.Create(StreamNamespace, string.Create(CultureInfo.InvariantCulture,
            $"{reader.CharacterId:D}/{reader.CharacterSessionId:D}/{itemId:D}/{version}"));

    /// <summary>Tells a game from the one that replaced it in the same stream.</summary>
    public static Guid GameId(Guid streamId, long streamVersion) =>
        NameBasedIds.Create(streamId, streamVersion.ToString(CultureInfo.InvariantCulture));
}
