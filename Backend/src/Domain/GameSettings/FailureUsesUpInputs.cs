namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>The workbenches where a failed attempt uses up every scanned card, as a success does (SPEC-55).</summary>
public sealed record FailureUsesUpInputs(bool MedicalChemistryLab, bool BiochemistryLab, bool TechnicalWorkbench)
{
    /// <summary>In force until an administrator saves other switches.</summary>
    public static FailureUsesUpInputs Default { get; } = new(false, false, false);
}
