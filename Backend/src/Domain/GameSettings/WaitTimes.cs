namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>How long players wait for a fictional analysis or assembly, in seconds (SPEC-55).</summary>
public sealed record WaitTimes(
    int MedicalAnalysisSeconds,
    int MedicalChemistryLabSeconds,
    int BiochemistryLabSeconds,
    int TechnicalWorkbenchSeconds)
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
        && IsInRange(TechnicalWorkbenchSeconds);

    private static bool IsInRange(int seconds) => seconds is >= MinimumSeconds and <= MaximumSeconds;
}
