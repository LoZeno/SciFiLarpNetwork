namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>Rules of the fictional encryption of personal files and messages (WEBFORM-22).</summary>
public static class EncryptionRules
{
    /// <summary>How long a request lasts. It starts again once when a helper opens the request, and once when it is approved.</summary>
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(5);

    public const int RequestCodeLength = 6;

    /// <summary>The level a helper gives.</summary>
    /// <param name="improvements">How many times the helper has a skill with Improves Cybersecurity.</param>
    public static int LevelOf(int improvements) => 1 + improvements;
}
