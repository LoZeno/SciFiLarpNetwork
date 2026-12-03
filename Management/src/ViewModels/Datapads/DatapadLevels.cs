namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>Hacking difficulties and encryption levels: whole numbers of 0 or more, with no maximum in the rules.</summary>
public static class DatapadLevels
{
    /// <summary>The API reads a level as a 32-bit whole number.</summary>
    public static decimal Maximum => int.MaxValue;

    public static bool IsValid(decimal? level) =>
        level is { } value && value >= 0 && value <= Maximum && value == decimal.Truncate(value);
}
