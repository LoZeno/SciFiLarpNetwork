using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.News;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The news service of a breached network, named by the network's identifier. A success lets the hacker plant one story in
/// that breach (SPEC-56).
/// </summary>
internal sealed class PlantedStoryChallengeTarget(PlantingStateReader plantings, TimeProvider timeProvider) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.PlantedStory;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken)
    {
        if (actor.Breach is not { } breach
            || breach.NetworkId != targetId
            || await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open
            || await plantings.ReadAsync(session, open, cancellationToken) is not { } planting)
        {
            return null;
        }

        return planting.Unused is not null
            ? new ChallengeTargetState(planting.NetworkName, Level: 0)
            : new ChallengeTargetState(planting.NetworkName, planting.NetworkLevel, planting.Bonus,
                Refusal: await RefusalAsync(session, breach, planting, cancellationToken));
    }

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        if (challengeId is not { } wonChallengeId || actor.Breach is not { } breach)
        {
            return;
        }

        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (stream.Aggregate.IsStillOpen(breach)
            && stream.Aggregate.Planting is null
            && await plantings.ReadAsync(session, stream.Aggregate, cancellationToken) is { HackerLevel: { } hackerLevel } planting)
        {
            stream.AppendOne(new BreachPlantingWon(breach.BreachId, breach.CharacterId, breach.NetworkId,
                stream.Aggregate.DeviceId, planting.Difficulty, hackerLevel, wonChallengeId, timeProvider.GetUtcNow()));
        }
    }

    private async Task<ChallengeRefusal?> RefusalAsync(IQuerySession session, OpenBreach breach, PlantingState planting,
        CancellationToken cancellationToken) =>
        !planting.IsOffered ? ChallengeRefusal.PlantingNotAllowed
        : await session.HasLivePlantedStoryAsync(breach.CharacterId, breach.NetworkId, timeProvider.GetUtcNow(),
            cancellationToken) ? ChallengeRefusal.PlantedStoryLive
        : null;
}
