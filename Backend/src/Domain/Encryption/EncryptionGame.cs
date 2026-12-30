using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>
/// The terms of one encryption game, fixed when it starts (SPEC-73): neither other settings nor other contents change it.
/// </summary>
/// <param name="OnlyLevel">The level of the folder something is moved into; <see langword="null"/> when the player chooses.</param>
public sealed record EncryptionGame(HackingSettings Settings, EncryptionScope Scope, int? OnlyLevel = null)
{
    /// <summary>The levels to choose from, with the time of each.</summary>
    public IReadOnlyList<EncryptionChoice> Choices(int lowestLevel, int highestLevel) =>
        [.. Levels(lowestLevel, highestLevel).Select(level => new EncryptionChoice(level, Seconds(level)))];

    public long Seconds(int level) => EncryptionEffort.Seconds(Settings, Scope, level);

    /// <summary>Whether <paramref name="scope"/> now needs more than this game was played for.</summary>
    public bool IsOutgrownBy(EncryptionScope scope, int level) =>
        EncryptionEffort.UnlimitedSeconds(Settings, scope, level) > EncryptionEffort.UnlimitedSeconds(Settings, Scope, level);

    /// <summary>The same for any of the levels to choose from.</summary>
    public bool IsOutgrownBy(EncryptionScope scope, int lowestLevel, int highestLevel) =>
        Levels(lowestLevel, highestLevel).Any(level => IsOutgrownBy(scope, level));

    /// <summary>
    /// Whether the rest of this game takes longer than all of <paramref name="anew"/>, whichever level is chosen. The contents
    /// have to be the reason: other settings alone never make it so.
    /// </summary>
    public bool IsLongerThan(EncryptionGame anew, TimeSpan played, int lowestLevel, int highestLevel)
    {
        var withTheseSettings = this with { Scope = anew.Scope };
        return Levels(lowestLevel, highestLevel).All(level =>
            Math.Max(anew.Seconds(level), withTheseSettings.Seconds(level)) < Seconds(level) - played.TotalSeconds);
    }

    private IEnumerable<int> Levels(int lowestLevel, int highestLevel)
    {
        var lowest = Math.Max(lowestLevel, OnlyLevel ?? lowestLevel);
        var highest = Math.Min(highestLevel, OnlyLevel ?? highestLevel);
        return Enumerable.Range(lowest, Math.Max(0, highest - lowest + 1));
    }
}
