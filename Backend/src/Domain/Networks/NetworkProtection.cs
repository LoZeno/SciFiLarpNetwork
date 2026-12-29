namespace SciFiLarpNetwork.Backend.Domain.Networks;

/// <summary>
/// The protection level of a network: what a hacker must beat to breach it (SPEC-68). It is a whole number of 0 or more,
/// with no maximum; at 0 the network opens without a challenge.
/// </summary>
public static class NetworkProtection
{
    /// <summary>Also the level of every network stored before networks had one.</summary>
    public const int DefaultLevel = 1;

    public static bool IsValidLevel(int level) => level >= 0;
}
