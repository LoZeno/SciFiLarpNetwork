namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>The challenge whose success opens a target.</summary>
/// <param name="Difficulty">What was played, without what a bridge added; the target's own difficulty may no longer be
/// this.</param>
public sealed record WonChallenge(Guid ChallengeId, int Difficulty);
