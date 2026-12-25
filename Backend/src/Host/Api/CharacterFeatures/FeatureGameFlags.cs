using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

internal static class FeatureGameFlags
{
    /// <summary>
    /// Refuses an improvement flag as a flag that opens a feature: it counts only with its access flag, which is the
    /// one that opens the feature.
    /// </summary>
    public static IReadOnlyList<GameFlag> Checked(IReadOnlyList<GameFlag> flags, string parameterName) =>
        flags.Any(flag => flag.IsImprovement)
            ? throw new ArgumentException(
                $"{string.Join(", ", flags.Where(flag => flag.IsImprovement))} raises a level and does not open a feature; require its access flag instead.",
                parameterName)
            : flags;
}
