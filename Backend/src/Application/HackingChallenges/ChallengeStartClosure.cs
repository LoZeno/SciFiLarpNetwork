namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <param name="Refusal"><see langword="null"/> when the request id is closed.</param>
/// <param name="Succeeded">Whether the closed request had been done; if not, it never will.</param>
/// <param name="ChallengeId">The challenge it had started; <see langword="null"/> when it opened an unprotected target.</param>
public sealed record ChallengeStartClosure(ChallengeRefusal? Refusal, bool Succeeded = false, Guid? ChallengeId = null);
