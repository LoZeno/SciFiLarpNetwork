namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A won challenge that lets the hacker plant one story in the breach.</summary>
/// <param name="Difficulty">What the challenge was worth when it was won.</param>
/// <param name="HackerLevel">The hacker's hacking level when it was won.</param>
public sealed record WonPlanting(Guid ChallengeId, int Difficulty, int HackerLevel);
