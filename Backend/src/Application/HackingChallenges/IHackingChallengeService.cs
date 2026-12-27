namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>The challenges characters play to break into something, or to track a hacker (CROSSCUT-03).</summary>
public interface IHackingChallengeService
{
    Task<ChallengeAnswer> StartAsync(ChallengeActor actor, ChallengeStart start, CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a start whose answer was lost: either it had been done, or a late copy of it is refused with
    /// <see cref="ChallengeRefusal.RequestCancelled"/> and spends no plug.
    /// </summary>
    Task<ChallengeStartClosure> CloseStartAsync(ChallengeActor actor, Guid requestId, CancellationToken cancellationToken = default);

    /// <returns>The challenge running in this session, or <see langword="null"/>.</returns>
    Task<HackingChallenge?> FindRunningAsync(ChallengeActor actor, CancellationToken cancellationToken = default);

    Task<ChallengeAnswer> GetAsync(ChallengeActor actor, Guid challengeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Plays the keys not handled before, as many as the cap lets in. The answer tells the number of the next key, so
    /// sending a group again is safe.
    /// </summary>
    Task<ChallengeAnswer> PlayAsync(ChallengeActor actor, Guid challengeId, KeyGroup group,
        CancellationToken cancellationToken = default);

    /// <summary>Ends the challenge as a failure; one that ended before stays as it was.</summary>
    Task<ChallengeAnswer> GiveUpAsync(ChallengeActor actor, Guid challengeId, CancellationToken cancellationToken = default);
}
