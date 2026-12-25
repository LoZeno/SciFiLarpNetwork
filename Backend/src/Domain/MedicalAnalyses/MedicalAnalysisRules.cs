using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>Rules of the medical analyses a character runs (WEBFORM-06).</summary>
public static class MedicalAnalysisRules
{
    /// <summary>How many analyses a character may start within <see cref="StartWindow"/>, so codes cannot be guessed.</summary>
    public const int MaximumStarts = 10;

    public static readonly TimeSpan StartWindow = TimeSpan.FromMinutes(1);

    private static readonly Guid StreamNamespace = new("c1f6a2de-7b04-4f0b-9a37-5d2e8c60b1f4");

    /// <summary>
    /// The one stream of a character's analyses. Every start is appended to it, so one analysis runs at a time and the
    /// limit of starts holds when two starts overlap.
    /// </summary>
    public static Guid StreamId(Guid characterId) => NameBasedIds.Create(StreamNamespace, characterId.ToString("D"));

    /// <summary>How long the character must wait before the next start; <see langword="null"/> when it may start now.</summary>
    /// <param name="recentStarts">The character's latest starts, oldest first.</param>
    public static TimeSpan? WaitBeforeStart(IReadOnlyList<DateTimeOffset> recentStarts, DateTimeOffset now)
    {
        if (recentStarts.Count < MaximumStarts)
        {
            return null;
        }

        var wait = recentStarts[^MaximumStarts] + StartWindow - now;
        return wait > TimeSpan.Zero ? wait : null;
    }
}
