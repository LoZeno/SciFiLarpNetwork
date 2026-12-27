using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>
/// The formulas of a simulated hacking challenge and of the encryption minigame (SPEC-26). Levels and difficulties
/// have no maximum, so the results that grow with them are <see langword="long"/>.
/// </summary>
public static class HackingRules
{
    /// <summary>The characters a target or a penalty character is drawn from.</summary>
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public const int MaximumDurationSeconds = 3600;

    /// <param name="hackingLevel"><see langword="null"/> for a character that can't hack, which a plug doesn't change.</param>
    /// <param name="plugBoost">The levels a plug adds; 0 without one.</param>
    public static decimal? EffectiveLevel(int? hackingLevel, decimal plugBoost) =>
        // A boost has no maximum, so the largest one would overflow the sum.
        hackingLevel + Math.Min(plugBoost, decimal.MaxValue - int.MaxValue);

    public static long RequiredHits(HackingSettings settings, int difficulty) =>
        Math.Max(1, settings.RequiredHitsBase + ((long)settings.RequiredHitsPerDifficulty * difficulty));

    /// <summary>The time to play, with half seconds rounded up.</summary>
    public static int DurationSeconds(HackingSettings settings, decimal effectiveLevel)
    {
        // Any higher level reaches the maximum too, and the cut keeps the product from overflowing.
        var countedLevel = Math.Min(effectiveLevel, MaximumDurationSeconds);
        var seconds = settings.DurationBaseSeconds + (settings.DurationSecondsPerLevel * countedLevel);
        return (int)Math.Min(MaximumDurationSeconds, Math.Round(seconds, MidpointRounding.AwayFromZero));
    }

    /// <summary>How long after a failure the same character can't try the same target again; 0 when it can at once.</summary>
    public static long CooldownSeconds(HackingSettings settings, int difficulty) =>
        (long)settings.CooldownSecondsPerDifficulty * difficulty;

    /// <summary>The keys the encryption minigame asks for.</summary>
    public static long EncryptionKeys(HackingSettings settings, int encryptionLevel) =>
        Math.Max(1, settings.MaxKeystrokesPerSecond * ShortestEncryptionSeconds(settings, encryptionLevel));

    /// <summary>How long the encryption minigame takes at least.</summary>
    public static long ShortestEncryptionSeconds(HackingSettings settings, int encryptionLevel) =>
        (long)settings.EncryptionSecondsPerLevel * encryptionLevel;
}
