namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>
/// How long players wait for a fictional analysis, assembly or identification, in seconds (SPEC-55, SPEC-63). The
/// identification waits have default values, so wait times saved before they existed are read with them.
/// </summary>
public sealed record WaitTimes(
    int MedicalAnalysisSeconds,
    int MedicalChemistryLabSeconds,
    int BiochemistryLabSeconds,
    int TechnicalWorkbenchSeconds,
    int ItemIdentificationSeconds = 5,
    int SubstanceIdentificationSeconds = 5)
{
    public const int MinimumSeconds = 0;

    public const int MaximumSeconds = 600;

    /// <summary>In force until an administrator saves other wait times.</summary>
    public static WaitTimes Default { get; } = new(30, 45, 45, 45);

    /// <summary>A method, not a property, so it is not stored in events.</summary>
    public bool IsValid() =>
        IsInRange(MedicalAnalysisSeconds)
        && IsInRange(MedicalChemistryLabSeconds)
        && IsInRange(BiochemistryLabSeconds)
        && IsInRange(TechnicalWorkbenchSeconds)
        && IsInRange(ItemIdentificationSeconds)
        && IsInRange(SubstanceIdentificationSeconds);

    private static bool IsInRange(int seconds) => seconds is >= MinimumSeconds and <= MaximumSeconds;
}
