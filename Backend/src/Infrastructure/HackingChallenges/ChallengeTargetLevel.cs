namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>How hard a target is now.</summary>
/// <param name="Bonus">
/// What the feature adds for this try. A feature whose bonus does not count on an unprotected target gives 0 for level 0.
/// </param>
public sealed record ChallengeTargetLevel(int Level, int Bonus = 0);
