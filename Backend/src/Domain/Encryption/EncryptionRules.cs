using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>Rules of the fictional encryption of personal files, messages and datapads (WEBFORM-22, SPEC-73).</summary>
public static class EncryptionRules
{
    /// <summary>How long a request that nobody opened lasts.</summary>
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(5);

    /// <summary>How long the owner can confirm after the approval.</summary>
    public static readonly TimeSpan ApprovedLifetime = TimeSpan.FromMinutes(30);

    /// <summary>The time for pauses that an opened request has beyond its game.</summary>
    public static readonly TimeSpan PauseAllowance = TimeSpan.FromMinutes(30);

    public const int RequestCodeLength = 6;

    /// <summary>The lowest level a helper gives.</summary>
    public const int MinimumLevel = 1;

    private const decimal SlowKeysPerSecond = 1.5m;

    /// <summary>
    /// How long a request lasts from its opening: its longest game played at a slow pace, and the time for pauses.
    /// </summary>
    /// <param name="longestGameSeconds">The shortest time of the level offered that takes longest.</param>
    public static TimeSpan OpenedRequestLifetime(HackingSettings settings, long longestGameSeconds)
    {
        var slowPace = Math.Min(SlowKeysPerSecond, settings.MaxKeystrokesPerSecond / 2m);
        var slowGameSeconds = Math.Ceiling(EncryptionEffort.Keys(settings, longestGameSeconds) / slowPace);
        return PauseAllowance + TimeSpan.FromSeconds((double)slowGameSeconds);
    }
}
