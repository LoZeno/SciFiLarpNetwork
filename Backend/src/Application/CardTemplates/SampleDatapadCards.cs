using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview a datapad-card template: one with every field set, one with very long text and
/// the longest access code, one with the shortest access code and no description, and one of an archived datapad, so a
/// template meets the cases real data can bring.
/// </summary>
public static class SampleDatapadCards
{
    public static IReadOnlyList<DatapadCard> Cards { get; } =
    [
        new("Captain's log", "ORION7KX", "A scuffed datapad holding the ship's last log entries.",
            "2b4d6f8a0c1e4a3b5d7f9b1c3e5a7d9f", IsArchived: false),
        new("Encrypted Field Journal of the Third Deep-Space Survey Expedition to the Outer Nebula Relay Stations",
            "ZQ9X4W8V2T6R1P5M",
            "A heavy, dented datapad wrapped in tape, its screen cracked from corner to corner. The survey crew kept " +
            "every observation here: star charts, failed repairs, arguments about rations, and a final entry that " +
            "stops in the middle of a sentence. Whoever finds it should read the last pages first, and quickly.",
            "6e8a0c2b4d1f4e3a5c7b9d1f3a5c7e9b", IsArchived: false),
        new("Cargo manifest", "CARGO1", null, "a1c3e5b7d9f04b2d4f6a8c0e2b4d6f8a", IsArchived: false),
        new("Old patrol orders", "PATROL42", "Orders for a patrol route nobody flies any more.",
            "f0b2d4a6c8e14f3b5d7a9c1e3f5b7d9c", IsArchived: true)
    ];
}
