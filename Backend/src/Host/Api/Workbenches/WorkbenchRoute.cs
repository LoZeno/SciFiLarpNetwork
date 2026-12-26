using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>Where a workbench is in the API. One controller serves every workbench listed here.</summary>
/// <param name="Name">The workbench's name in its address.</param>
public sealed record WorkbenchRoute(string Name, WorkbenchDefinition Definition, string Relation, string TitleKey)
{
    public const string Root = "/api/v1/device/workbenches";

    /// <summary>The route value that holds <see cref="Name"/>.</summary>
    public const string Parameter = "workbench";

    public static WorkbenchRoute MedicalChemistryLab { get; } = new(
        "medical-chemistry-lab", WorkbenchDefinition.MedicalChemistryLab, SirenRelations.MedicalChemistryLab,
        "workbenches.medicalChemistryLab");

    public static WorkbenchRoute BiochemistryLab { get; } = new(
        "biochemistry-lab", WorkbenchDefinition.BiochemistryLab, SirenRelations.BiochemistryLab, "workbenches.biochemistryLab");

    public static WorkbenchRoute TechnicalWorkbench { get; } = new(
        "technical-workbench", WorkbenchDefinition.TechnicalWorkbench, SirenRelations.TechnicalWorkbench,
        "workbenches.technicalWorkbench");

    private static readonly WorkbenchRoute[] All = [MedicalChemistryLab, BiochemistryLab, TechnicalWorkbench];

    public string Path => $"{Root}/{Name}";

    public CharacterFeature Feature => new(Relation, Path, TitleKey, [Definition.AccessFlag]);

    public static WorkbenchRoute? Find(string? name) => All.FirstOrDefault(route => route.Name == name);
}
