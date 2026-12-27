using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.CardIdentifications;

/// <summary>Rules of the card identifications a character runs (SPEC-63).</summary>
public static class CardIdentificationRules
{
    private static readonly Guid StreamNamespace = new("7e4b1d52-3c8f-4a96-b0d7-92f5a1c36e08");

    /// <summary>
    /// The one stream of a character's identifications, of items and substances alike, so one runs at a time on both
    /// screens together.
    /// </summary>
    public static Guid StreamId(Guid characterId) => NameBasedIds.Create(StreamNamespace, characterId.ToString("D"));
}
