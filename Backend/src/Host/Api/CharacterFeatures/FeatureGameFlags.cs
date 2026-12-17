using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

internal static class FeatureGameFlags
{
    /// <summary>
    /// Refuses an improvement flag as the flag a feature needs: it counts only with its access flag, which is the one
    /// that opens the feature.
    /// </summary>
    public static GameFlag Checked(GameFlag flag, string parameterName) =>
        flag.IsImprovement
            ? throw new ArgumentException(
                $"{flag} raises a level and does not open a feature; require its access flag instead.", parameterName)
            : flag;
}
