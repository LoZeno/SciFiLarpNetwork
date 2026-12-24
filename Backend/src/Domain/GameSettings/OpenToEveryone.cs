using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>The features every signed-in character may use as if it owned their access flag (SPEC-55).</summary>
public sealed record OpenToEveryone(
    bool SubstanceIdentification,
    bool ToxinIdentification,
    bool MedicalAnalysis,
    bool MedicalChemistryLab,
    bool BiochemistryLab,
    bool TechnicalWorkbench)
{
    /// <summary>In force until an administrator saves other switches.</summary>
    public static OpenToEveryone Default { get; } = new(false, false, false, false, false, false);

    /// <summary>The access flags of the open features, which every character counts as owning.</summary>
    public IReadOnlySet<GameFlag> WaivedAccessFlags() =>
        new[]
        {
            (IsOpen: SubstanceIdentification, Flag: GameFlag.GivesChemicalIdentification),
            (IsOpen: ToxinIdentification, Flag: GameFlag.GivesToxinIdentification),
            (IsOpen: MedicalAnalysis, Flag: GameFlag.GivesMedicalAnalysis),
            (IsOpen: MedicalChemistryLab, Flag: GameFlag.AccessMedicalChemistryLab),
            (IsOpen: BiochemistryLab, Flag: GameFlag.AccessBiochemistryLab),
            (IsOpen: TechnicalWorkbench, Flag: GameFlag.AccessTechnicalWorkbench)
        }
        .Where(feature => feature.IsOpen)
        .Select(feature => feature.Flag)
        .ToHashSet();
}
