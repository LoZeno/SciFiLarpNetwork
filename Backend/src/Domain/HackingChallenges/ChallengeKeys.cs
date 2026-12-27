namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>Plays the keys of a challenge (CROSSCUT-03).</summary>
public static class ChallengeKeys
{
    /// <summary>
    /// Plays <paramref name="keys"/> in order until the challenge is won or the cap lets no more in. The keys not taken
    /// change nothing and keep their numbers.
    /// </summary>
    /// <param name="keys">The keys from number <see cref="ChallengeProgress.NextKey"/> on.</param>
    /// <returns>The same progress when no key was taken.</returns>
    public static ChallengeProgress Play(ChallengeProgress progress, ChallengeTerms terms, string keys, DateTimeOffset now)
    {
        var played = progress;
        foreach (var key in keys.Take(KeystrokeAllowance.Available(progress, terms, now)))
        {
            if (played.IsWon(terms))
            {
                break;
            }

            played = played with
            {
                NextKey = played.NextKey + 1,
                Hits = HitsAfter(key, played),
                Characters = ChallengeCharacters.Draw(terms.PenaltyCharacterCount)
            };
        }

        var taken = played.NextKey - progress.NextKey;
        return taken == 0
            ? progress
            : played with { KeysCountedUpTo = KeystrokeAllowance.Spend(progress, terms, now, taken) };
    }

    extension(ChallengeProgress progress)
    {
        public bool IsWon(ChallengeTerms terms) => progress.Hits >= terms.RequiredHits;
    }

    private static long HitsAfter(char key, ChallengeProgress progress)
    {
        var typed = char.ToUpperInvariant(key);
        return typed == progress.Characters.Target ? progress.Hits + 1
            : progress.Characters.Penalties.Contains(typed, StringComparison.Ordinal) ? Math.Max(0, progress.Hits - 1)
            : progress.Hits;
    }
}
