using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>What the server knows about a challenge that is about to start with a plug.</summary>
/// <param name="HackingLevel">The character's level, <see langword="null"/> without Access Hacking (SPEC-26).</param>
/// <param name="Difficulty">The final difficulty, with every bonus, such as the remote one of SPEC-50.</param>
/// <param name="BreachId">The network breach the challenge is played in, when there is one.</param>
public sealed record PlugChallenge(Guid ChallengeId, Guid CharacterId, int? HackingLevel, HackingTarget Target, int Difficulty,
    Guid? BreachId = null);
