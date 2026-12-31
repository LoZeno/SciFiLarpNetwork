using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The folders, or the files, of the Storages that are open in a breach. Everything above the target must be open to the
/// hacker, and a success opens the target for the rest of that breach.
/// </summary>
internal sealed class StorageItemChallengeTarget(HackingTarget kind, BreachStorageReader storages, BreachItemOpenings openings)
    : IChallengeTarget
{
    public HackingTarget Kind => kind;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken) =>
        actor.Breach is { } breach
        && await storages.FindHolderAsync(session, breach, targetId, cancellationToken) is { } access
        && access.Describe(kind, targetId) is { } item
            ? new ChallengeTargetState(item.TargetName, access.Find(targetId) is { IsOpen: true } ? 0 : item.Level,
                Version: access.Storage.Version)
            : null;

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        WonChallenge? won, CancellationToken cancellationToken)
    {
        if (won is { ChallengeId: var wonChallengeId }
            && state.Level > 0
            && actor.Breach is { } breach
            && await storages.FindHolderAsync(session, breach, targetId, cancellationToken) is { } access
            && access.Describe(kind, targetId) is { } item)
        {
            await openings.TryAppendHackedAsync(session, breach, item, state.Version, wonChallengeId, cancellationToken);
        }
    }
}
