using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <param name="Version">The section version the save is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WaitTimesSaveRequest(
    [Range(0, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] int MedicalAnalysisSeconds,
    [property: JsonRequired] int MedicalChemistryLabSeconds,
    [property: JsonRequired] int BiochemistryLabSeconds,
    [property: JsonRequired] int TechnicalWorkbenchSeconds,
    [property: JsonRequired] int ItemIdentificationSeconds,
    [property: JsonRequired] int SubstanceIdentificationSeconds)
{
    public WaitTimes ToValues() =>
        new(MedicalAnalysisSeconds, MedicalChemistryLabSeconds, BiochemistryLabSeconds, TechnicalWorkbenchSeconds,
            ItemIdentificationSeconds, SubstanceIdentificationSeconds);
}
