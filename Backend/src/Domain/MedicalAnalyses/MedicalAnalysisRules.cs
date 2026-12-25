using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>Rules of the medical analyses a character runs (WEBFORM-06).</summary>
public static class MedicalAnalysisRules
{
    private static readonly Guid StreamNamespace = new("c1f6a2de-7b04-4f0b-9a37-5d2e8c60b1f4");

    /// <summary>
    /// The one stream of a character's analyses. Every start is appended to it, so one analysis runs at a time and the
    /// limit of starts holds when two starts overlap.
    /// </summary>
    public static Guid StreamId(Guid characterId) => NameBasedIds.Create(StreamNamespace, characterId.ToString("D"));
}
