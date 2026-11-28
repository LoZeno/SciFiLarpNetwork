using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview an item-card template: one with every field set, one with very long text,
/// one with no optional field, and one of an archived item, so a template meets the cases real data can bring.
/// </summary>
public static class SampleItemCards
{
    public static IReadOnlyList<ItemCard> Cards { get; } =
    [
        new("Medical", "Field medkit", "3f2a9c4e7b1d4e8a9c6b2d5e8f1a3c7b",
            "A sealed kit of bandages, gel and a single-use injector.",
            "Restores 2 hit points to one character.", 3, new DateOnly(2027, 6, 30), IsArchived: false),
        new("Experimental Prototype Hyperspatial Engineering Apparatus",
            "Grand Unified Resonance Calibrator of the Ninth Outer Rim Assembly, Mark XVII Deluxe Edition",
            "8d4b2f6a1c3e4d7f9a0b5c8e2f6d1a4b",
            "An ornate, humming contraption covered in dials, valves and blinking lights, built by a committee of " +
            "engineers who never agreed on anything, so every part does two things and none of them well. It must " +
            "be held level at all times, kept away from water, and never pointed at anyone you like.",
            "When activated next to a damaged ship system, roll a die: on an even number the system is repaired for " +
            "the rest of the scene; on an odd number it is repaired, but every light on the ship blinks for an hour " +
            "and the engineer in charge must explain the noise to the captain.",
            999, new DateOnly(2099, 12, 31), IsArchived: false),
        new("Tool", "Plasma cutter", "c5e1a7d3b9f24c6e8a0d2b4f6e8c1a3d", null, null, null, null, IsArchived: false),
        new("Weapon", "Old blaster", "e7b3d9f1a5c24e6b8d0f2a4c6e8b1d3f",
            "A scratched sidearm from a war nobody remembers.", null, null, null, IsArchived: true)
    ];
}
