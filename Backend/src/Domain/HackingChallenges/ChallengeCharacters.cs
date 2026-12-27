using System.Security.Cryptography;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>The secret characters the next key is checked against. They never leave the server.</summary>
/// <param name="Target">The key that makes a hit.</param>
/// <param name="Penalties">The keys that take a hit away; all different, and never the target.</param>
public sealed record ChallengeCharacters(char Target, string Penalties)
{
    public static ChallengeCharacters Draw(int penaltyCount)
    {
        var shuffled = HackingRules.Alphabet.ToCharArray();
        RandomNumberGenerator.Shuffle<char>(shuffled);
        return new ChallengeCharacters(shuffled[0], new string(shuffled, 1, penaltyCount));
    }

    /// <summary>Hides the characters, so a log or an error message that holds this record does not tell them.</summary>
    public override string ToString() => nameof(ChallengeCharacters);
}
