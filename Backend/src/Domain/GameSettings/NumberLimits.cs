namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>The smallest and largest whole number a setting may have.</summary>
public sealed record NumberLimits(int Minimum, int Maximum)
{
    public bool Allow(int value) => value >= Minimum && value <= Maximum;
}
