using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>Rules of the fictional encryption of personal files and messages (WEBFORM-22).</summary>
public static class EncryptionRules
{
    /// <summary>How long a request lasts when it is made, and again once it is approved.</summary>
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(5);

    public const int RequestCodeLength = 6;

    /// <summary>The lowest level a helper gives.</summary>
    public const int MinimumLevel = 1;

    private const decimal SlowKeysPerSecond = 1.5m;

    /// <summary>
    /// How long a request lasts from its first opening: its usual time after a game at the helper's highest level, played at
    /// a slow pace.
    /// </summary>
    public static TimeSpan OpenedRequestLifetime(HackingSettings settings, int helperLevel)
    {
        var slowPace = Math.Min(SlowKeysPerSecond, settings.MaxKeystrokesPerSecond / 2m);
        var slowGameSeconds = Math.Ceiling(HackingRules.EncryptionKeys(settings, helperLevel) / slowPace);
        return RequestLifetime + TimeSpan.FromSeconds((double)slowGameSeconds);
    }
}
