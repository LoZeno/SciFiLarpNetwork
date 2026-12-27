namespace SciFiLarpNetwork.Backend.Domain.StartLimits;

/// <summary>
/// How often a character may start something that takes time, so a script cannot try every code or mix (WEBFORM-06,
/// WEBFORM-23). Each feature counts its own starts.
/// </summary>
public static class CharacterStartLimit
{
    /// <summary>How many starts a character has within <see cref="Window"/>, unless the feature sets its own number.</summary>
    public const int MaximumStarts = 10;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>How long the character must wait before the next start; <see langword="null"/> when it may start now.</summary>
    /// <param name="recentStarts">The character's latest starts, oldest first.</param>
    public static TimeSpan? WaitBeforeStart(IReadOnlyList<DateTimeOffset> recentStarts, DateTimeOffset now,
        int maximumStarts = MaximumStarts)
    {
        if (recentStarts.Count < maximumStarts)
        {
            return null;
        }

        var wait = recentStarts[^maximumStarts] + Window - now;
        return wait > TimeSpan.Zero ? wait : null;
    }

    /// <returns>The starts to keep after one more, oldest first; older ones no longer matter to the limit.</returns>
    public static IReadOnlyList<DateTimeOffset> Append(IReadOnlyList<DateTimeOffset> recentStarts, DateTimeOffset start,
        int maximumStarts = MaximumStarts) =>
        [.. recentStarts.Append(start).TakeLast(maximumStarts)];
}
