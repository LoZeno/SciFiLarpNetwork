using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview an ingredient-card template: one with every field set, one with very long
/// text, one with no optional field, and one of an archived ingredient, so a template meets the cases real data can
/// bring.
/// </summary>
public static class SampleIngredientCards
{
    public static IReadOnlyList<SubstanceCard> Cards { get; } =
    [
        new("Botanical", "Glowmoss extract", "4a7c1e9b3d5f4a2c8e6b0d9f1a3c5e7b", SubstanceUseMode.Contact,
            "A pale green paste that glows faintly in the dark.", null, 0, new DateOnly(2027, 3, 31), IsArchived: false),
        new("Rare Interstellar Crystalline Mineral Compound Harvested From Comet Tails",
            "Purified Essence of the Seventh Moon of the Outer Nebula Gas Giant, Triple-Filtered Laboratory Grade",
            "9e3b7d1f5a2c4e6b8d0a2c4e6f8b1d3a", SubstanceUseMode.Inhalation,
            "A shimmering violet vapour sealed in a pressurized glass sphere, collected by a crew of miners who swear " +
            "it hums a tune nobody can remember afterwards. It must be kept cold, kept dark, and never opened near an " +
            "open flame, a curious child, or anyone who still owes the miners money.",
            null, 0, new DateOnly(2099, 12, 31), IsArchived: false),
        new("Mineral", "Iron filings", "b2d4f6a8c0e24b6d8f0a2c4e6b8d0f2a", SubstanceUseMode.Inert, null, null, 0, null,
            IsArchived: false),
        new("Fungal", "Old spore dust", "d6f8b0d2a4c64e8a0c2e4b6d8f0a2c4e", SubstanceUseMode.Ingestion,
            "Grey dust from a ruined greenhouse.", null, 0, null, IsArchived: true)
    ];
}
