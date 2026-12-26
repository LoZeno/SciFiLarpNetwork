using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Workbenches;

/// <summary>What makes one workbench different from the others (WEBFORM-23).</summary>
/// <param name="ImprovementFlag">Each skill with it adds to the character's level at the workbench.</param>
/// <param name="MadeRoles">The roles of the substances the workbench makes; a recipe of any other role makes nothing.</param>
/// <param name="WaitSeconds">Picks the workbench's wait time.</param>
/// <param name="FailureUsesUpInputs">Picks the workbench's failure switch.</param>
public sealed record WorkbenchDefinition(
    Workbench Workbench,
    GameFlag AccessFlag,
    GameFlag ImprovementFlag,
    IReadOnlyList<SubstanceRole> MadeRoles,
    Func<WaitTimes, int> WaitSeconds,
    Func<FailureUsesUpInputs, bool> FailureUsesUpInputs)
{
    public static WorkbenchDefinition MedicalChemistryLab { get; } = new(
        Workbench.MedicalChemistryLab,
        GameFlag.AccessMedicalChemistryLab,
        GameFlag.ImprovesMedicalChemistry,
        [SubstanceRole.Medicine],
        waitTimes => waitTimes.MedicalChemistryLabSeconds,
        switches => switches.MedicalChemistryLab);

    public static WorkbenchDefinition BiochemistryLab { get; } = new(
        Workbench.BiochemistryLab,
        GameFlag.AccessBiochemistryLab,
        GameFlag.ImprovesBiochemistry,
        [SubstanceRole.Toxin, SubstanceRole.Drug],
        waitTimes => waitTimes.BiochemistryLabSeconds,
        switches => switches.BiochemistryLab);

    public static WorkbenchDefinition Of(Workbench workbench) =>
        workbench switch
        {
            Workbench.MedicalChemistryLab => MedicalChemistryLab,
            Workbench.BiochemistryLab => BiochemistryLab,
            _ => throw new ArgumentOutOfRangeException(nameof(workbench), workbench, "Not a workbench.")
        };
}
