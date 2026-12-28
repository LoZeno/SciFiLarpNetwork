using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>
/// One kind of thing that challenges are played against, registered by the feature that owns it. The feature decides who
/// may try it and what a success opens; the challenge does the rest.
/// </summary>
/// <remarks>
/// A command that loses a race runs again in a new session, so both methods may be called more than once for one
/// challenge. Everything they write must go to the given session.
/// </remarks>
public interface IChallengeTarget
{
    HackingTarget Kind { get; }

    /// <summary>
    /// Checks everything the feature asks for: that the target exists and can be reached by this character in this session.
    /// Called when a challenge starts and again when it is won.
    /// </summary>
    /// <returns>
    /// Level 0 and no bonus for a target that is not protected or is already open to this character, which then needs no
    /// challenge; <see langword="null"/> only when the target is gone or out of reach.
    /// </returns>
    Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Appends what the success opens to <paramref name="session"/>, which the caller saves together with the success. It must
    /// append nothing when the target is already open to this character: a player can ask for it again at any time, and no
    /// limit of starts applies to a target without a challenge.
    /// </summary>
    /// <param name="state">What <see cref="FindAsync"/> answered to this command, in the same session.</param>
    /// <param name="challengeId"><see langword="null"/> when the target was not protected and no challenge was needed.</param>
    Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken);
}
