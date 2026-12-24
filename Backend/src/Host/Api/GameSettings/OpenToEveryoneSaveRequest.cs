using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <param name="Version">The section version the save is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OpenToEveryoneSaveRequest(
    [Range(0, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] bool SubstanceIdentification,
    [property: JsonRequired] bool ToxinIdentification,
    [property: JsonRequired] bool MedicalAnalysis,
    [property: JsonRequired] bool MedicalChemistryLab,
    [property: JsonRequired] bool BiochemistryLab,
    [property: JsonRequired] bool TechnicalWorkbench)
{
    public OpenToEveryone ToValues() =>
        new(SubstanceIdentification, ToxinIdentification, MedicalAnalysis, MedicalChemistryLab, BiochemistryLab,
            TechnicalWorkbench);
}
