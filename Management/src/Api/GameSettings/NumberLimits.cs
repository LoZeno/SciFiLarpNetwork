namespace SciFiLarpNetwork.Management.Api.GameSettings;

/// <summary>The smallest and largest whole number the API takes for a setting.</summary>
internal sealed record NumberLimits(int Minimum, int Maximum)
{
    /// <summary>The limits of every wait time, which the API does not list.</summary>
    public static NumberLimits WaitTimeSeconds { get; } = new(0, 600);

    public bool Allow(int value) => value >= Minimum && value <= Maximum;
}
