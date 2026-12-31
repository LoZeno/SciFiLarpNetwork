using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.News;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The stories active on a breached network. A success lets the hacker change the story for the rest of that breach. As with
/// <see cref="BreachNodeOpenings"/>, it cannot be saved at the same moment as the end of the breach.
/// </summary>
internal sealed class NewsStoryChallengeTarget(TimeProvider timeProvider) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.NewsStory;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken) =>
        actor.Breach is { } breach
        && await session.FindOpenBreachAsync(breach, cancellationToken) is { } open
        && await ActiveNews.FindAsync(session, breach.NetworkId, targetId, timeProvider.GetUtcNow(), cancellationToken)
            is { } story
            ? new ChallengeTargetState(story.Title, open.CanChange(story) ? 0 : story.HackingDifficulty)
            : null;

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        if (challengeId is not { } wonChallengeId || state.Level == 0 || actor.Breach is not { } breach)
        {
            return;
        }

        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (stream.Aggregate.IsStillOpen(breach))
        {
            stream.AppendOne(new BreachStoryOpened(breach.BreachId, breach.CharacterId, breach.NetworkId,
                stream.Aggregate.DeviceId, targetId, state.Name, state.Level, wonChallengeId, timeProvider.GetUtcNow()));
        }
    }
}
