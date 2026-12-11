using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview an access-card template: one with every field set, one with a very long title,
/// name, and event name, one without a title, and one valid for a single day, so a template meets the cases real data
/// can bring.
/// </summary>
public static class SampleAccessCards
{
    public static IReadOnlyList<AccessCard> Cards { get; } =
    [
        new(12, "Captain", "Mira Okonkwo", "Shadows over Kepler Station",
            new CardValidity(new DateOnly(2026, 5, 15), new DateOnly(2026, 5, 17)), "K7QM-3XRP-W9TD"),
        new(1048, "Senior Executive Liaison Officer of the Outer Colonies Trade and Mining Consortium",
            "Alexandria Theodora Vasquez-Montgomery-Lindqvist of the Seventh Orbital Habitat",
            "The Long Night of the Collapsing Relay Network: Third Chapter of the Frontier Saga",
            new CardValidity(new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 2)), "ZZ9Y-8WXV-7UTS"),
        new(7, null, "Rook", "Shadows over Kepler Station",
            new CardValidity(new DateOnly(2026, 5, 15), new DateOnly(2026, 5, 16)), "A2B3-C4D5-E6F7"),
        new(305, "Medic", "Jun Park", "Supply Run",
            new CardValidity(new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 7)), "HJKM-NPQR-STUV")
    ];
}
