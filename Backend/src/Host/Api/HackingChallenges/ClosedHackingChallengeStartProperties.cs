namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <param name="Succeeded">Whether the closed request had been done; if not, it never will.</param>
/// <param name="ChallengeId">The challenge it had started; left out when it opened an unprotected target.</param>
public sealed record ClosedHackingChallengeStartProperties(bool Succeeded, Guid? ChallengeId);
