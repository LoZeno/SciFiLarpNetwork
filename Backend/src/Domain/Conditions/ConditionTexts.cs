using SciFiLarpNetwork.Backend.Domain.Texts;

namespace SciFiLarpNetwork.Backend.Domain.Conditions;

/// <summary>Rules for the required description of a condition.</summary>
public static class ConditionTexts
{
    public const int MaximumDescriptionLength = 2000;

    /// <summary>A description is 1–2,000 characters after trimming, and storable (see <see cref="FreeText"/>).</summary>
    public static bool IsValidDescription(string? description) =>
        !string.IsNullOrWhiteSpace(description) &&
        description.Trim().Length <= MaximumDescriptionLength &&
        FreeText.IsStorable(description);
}
