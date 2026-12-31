namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>The challenge whose success opens a target.</summary>
/// <param name="Difficulty">What was played, which the target's own difficulty may no longer be.</param>
public sealed record WonChallenge(Guid ChallengeId, int Difficulty);
