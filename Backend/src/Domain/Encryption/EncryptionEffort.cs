using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>
/// How long an encryption takes (SPEC-73): each file or message inside pays for the levels it gains, and a group pays only
/// a part of the sum. Levels have no maximum, so the results are <see langword="long"/>.
/// </summary>
public static class EncryptionEffort
{
    private const int WholePercent = 100;
    private const int SecondsPerMinute = 60;

    /// <summary>The shortest time to play, up to the longest one of the settings.</summary>
    public static long Seconds(HackingSettings settings, EncryptionScope scope, int newLevel)
    {
        var seconds = UnlimitedSeconds(settings, scope, newLevel);
        return settings.LimitsEncryptionTime && scope.Kind != EncryptionScopeKind.OneItem
            ? Math.Min(seconds, (long)settings.LongestEncryptionMinutes * SecondsPerMinute)
            : seconds;
    }

    /// <summary>The time without the longest one, which tells whether there is more to protect than before.</summary>
    public static long UnlimitedSeconds(HackingSettings settings, EncryptionScope scope, int newLevel)
    {
        // An encryption that gains nothing still takes the time of one level.
        var nodeGain = Math.Max(1L, (long)newLevel - scope.NodeLevel);
        var itemGains = scope.Items.Sum(item => Math.Max(0L, (long)newLevel - item.Level) * item.Count);
        return scope.Kind switch
        {
            EncryptionScopeKind.OneItem => LevelSeconds(settings, nodeGain),
            EncryptionScopeKind.Folder => Math.Max(LevelSeconds(settings, nodeGain), GroupSeconds(settings, itemGains)),
            EncryptionScopeKind.Whole =>
                GroupSeconds(settings, Math.Max(itemGains, settings.EncryptionMinimumItems * nodeGain)),
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope.Kind, "Unknown kind of scope.")
        };
    }

    public static long Keys(HackingSettings settings, long seconds) =>
        Math.Max(1, settings.MaxKeystrokesPerSecond * seconds);

    private static long LevelSeconds(HackingSettings settings, long levels) => settings.EncryptionSecondsPerLevel * levels;

    private static long GroupSeconds(HackingSettings settings, long levels)
    {
        var hundredths = LevelSeconds(settings, levels) * settings.EncryptionGroupPercent;
        return (hundredths + WholePercent - 1) / WholePercent;
    }
}
