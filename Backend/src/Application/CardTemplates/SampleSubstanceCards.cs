using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview a substance-card template: one with every field set, one with very long text
/// and the highest efficacy, one with no optional field, and one of an archived substance, so a template meets the
/// cases real data can bring.
/// </summary>
public static class SampleSubstanceCards
{
    public static IReadOnlyList<SubstanceCard> Cards { get; } =
    [
        new("Medicine", "Stim-heal serum", SubstanceRole.Medicine, "1c3e5a7b9d2f4c6e8a0b2d4f6a8c1e3b", SubstanceUseMode.Injection,
            "A bright red serum in a single-use injector.", "Restores 2 hit points to one character.", 40,
            new DateOnly(2027, 6, 30), IsArchived: false),
        new("Experimental Neuro-Regenerative Pharmaceutical Compound of the Ninth Outer Rim Assembly",
            "Concentrated Tri-Phasic Cellular Restoration Elixir, Military Field Edition With Extended Shelf Life",
            SubstanceRole.Medicine, "5f7a9c1e3b5d4f6a8c0e2b4d6f8a0c2e", SubstanceUseMode.Ingestion,
            "A thick, bitter syrup that tastes of metal and burnt sugar, brewed in a field hospital by a medic who " +
            "never wrote the recipe down, so every batch is slightly different and none of them taste any better. " +
            "It must be shaken well, swallowed in one go, and followed by a very large glass of water.",
            "When swallowed after a battle, the character recovers every lost hit point at the end of the scene, " +
            "but cannot run, shout or tell a lie for the next hour, and must describe the taste to anyone who asks.",
            999, new DateOnly(2099, 12, 31), IsArchived: false),
        new("Drug", "Grey tonic", SubstanceRole.Drug, "7b9d1f3a5c7e4b9d1f3a5c7e9b1d3f5a", SubstanceUseMode.Ingestion, null, null, 0, null,
            IsArchived: false),
        new("Toxin", "Old nerve agent", SubstanceRole.Toxin, "c0e2a4b6d8f04c2e4a6b8d0f2a4c6e8b", SubstanceUseMode.Inhalation,
            "A cracked vial from a war nobody remembers.", null, 0, null, IsArchived: true)
    ];
}
