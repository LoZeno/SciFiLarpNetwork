namespace SciFiLarpNetwork.Backend.Tests.Domain.Hacking;

/// <summary>
/// The exact chance to win a challenge by random typing, as a Markov chain over the hits made. The player presses one of
/// 36 keys; one is the target, and each penalty character takes a hit away. It guards the default settings only.
/// </summary>
internal static class SuccessChance
{
    private const double PlayableKeys = 36;

    public static double Of(long requiredHits, int penaltyCharacters, int keystrokes)
    {
        const double hit = 1 / PlayableKeys;
        var penalty = penaltyCharacters / PlayableKeys;
        var chances = new double[requiredHits + 1];
        chances[0] = 1;
        for (var key = 0; key < keystrokes; key++)
        {
            var next = new double[chances.Length];
            next[^1] = chances[^1];
            for (var hits = 0; hits < requiredHits; hits++)
            {
                next[hits + 1] += chances[hits] * hit;
                next[Math.Max(0, hits - 1)] += chances[hits] * penalty;
                next[hits] += chances[hits] * (1 - hit - penalty);
            }

            chances = next;
        }

        return chances[^1];
    }
}
