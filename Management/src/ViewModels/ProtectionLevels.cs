namespace SciFiLarpNetwork.Management.ViewModels;

/// <summary>The rule of every protection level field: a whole number of 0 or more.</summary>
public static class ProtectionLevels
{
    /// <summary>The highest level the API can store.</summary>
    public static decimal Maximum => int.MaxValue;

    internal static bool IsValid(decimal? level) =>
        level is { } value && value >= 0 && value <= Maximum && value == decimal.Truncate(value);
}
