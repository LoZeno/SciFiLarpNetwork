using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The new story and the use of the won challenge are saved in one commit on the stream of the breach, so one challenge never
/// gives two stories, and none is saved once the breach has ended.
/// </summary>
internal sealed class BreachPlantingService(
    AttributedSessionFactory sessions,
    IContentBlockService contentBlocks,
    BreachStoryRequests requests,
    PlantingStateReader plantings,
    TimeProvider timeProvider) : IBreachPlantingService
{
    private const string Action = "breach/plant-story";

    public async Task<bool> IsOfferedAsync(OpenBreach breach, CancellationToken cancellationToken = default) =>
        (await GetAsync(breach, cancellationToken)).Outcome == BreachStoryOutcome.Succeeded;

    public async Task<BreachStoryResult<BreachPlanting>> GetAsync(OpenBreach breach,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open
            || await plantings.ReadAsync(session, open, cancellationToken) is not { } planting)
        {
            return new(BreachStoryOutcome.BreachEnded);
        }

        return planting.IsOffered
            ? new(BreachStoryOutcome.Succeeded,
                new BreachPlanting(breach.NetworkId, IsLocked: planting.Unused is null, planting.Difficulty))
            : new(BreachStoryOutcome.PlantingNotAllowed);
    }

    public async Task<BreachStoryResult<SavedBreachStory>> PlantAsync(OpenBreach breach, Guid requestId,
        PlantedStoryDraft draft, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new(BreachStoryOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(breach.CharacterId, Action, requestId, new { breach.BreachId, draft });
        return await BreachStoryRequests.RepeatedAsync(() => TryPlantAsync(breach, request, draft, cancellationToken));
    }

    public Task<BreachStoryResult<ClosedBreachStoryRequest>> CloseRequestAsync(OpenBreach breach, Guid requestId,
        CancellationToken cancellationToken = default) =>
        requests.CloseAsync(breach, Action, requestId, cancellationToken);

    public async Task<BreachStoryResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(OpenBreach breach, string? body,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var open = await session.FindOpenBreachAsync(breach, cancellationToken);
        return (open is null ? BreachStoryOutcome.BreachEnded
                : open.Planting is null ? BreachStoryOutcome.PlantingLocked
                : BodyProblem(body)) is { } refusal
            ? new(refusal)
            : new(BreachStoryOutcome.Succeeded, await contentBlocks.BuildAsync(body!, cancellationToken));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<BreachStoryResult<SavedBreachStory>?> TryPlantAsync(OpenBreach breach, ClientRequest request,
        PlantedStoryDraft draft, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        if (await BreachStoryRequests.FindAnswerAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (!stream.Aggregate.IsStillOpen(breach)
            || await plantings.ReadAsync(session, stream.Aggregate, cancellationToken) is not { } planting)
        {
            return new(BreachStoryOutcome.BreachEnded);
        }

        if (planting.Unused is not { } won)
        {
            // Another copy of this request may have planted the story after its id was looked up.
            return await BreachStoryRequests.FindAnswerAsync(session, request, cancellationToken)
                   ?? new(BreachStoryOutcome.PlantingLocked);
        }

        var now = NewsStoryTimes.ToStoredPrecision(timeProvider.GetUtcNow());
        if (await session.HasLivePlantedStoryAsync(breach.CharacterId, breach.NetworkId, now, cancellationToken))
        {
            return new(BreachStoryOutcome.PlantedStoryLive);
        }

        if (Problem(draft) is { } problem)
        {
            return new(problem);
        }

        var storyId = Guid.NewGuid();
        AppendStory(session, stream, storyId, draft, planting, won, now);
        return await requests.TrySaveAsync(session, request, new SavedClientRequest(storyId, RecordVersion: 1),
            cancellationToken);
    }

    private static void AppendStory(IDocumentSession session, IEventStream<BreachDocument> stream, Guid storyId,
        PlantedStoryDraft draft, PlantingState planting, WonPlanting won, DateTimeOffset now)
    {
        var open = stream.Aggregate!;
        var title = draft.Title!.Trim();
        var startsAt = PlantingRules.StartOf(now);
        session.Events.StartStream<NewsStoryDocument>(storyId, new NewsStoryPlanted(storyId, open.NetworkId,
            open.CharacterId, draft.Byline!.Trim(), title, draft.Body!, startsAt,
            PlantingRules.EndOf(startsAt, planting.Settings),
            planting.Difficulty, won.Difficulty, won.HackerLevel, won.ChallengeId, now));
        stream.AppendOne(new BreachStoryPlanted(open.BreachId, open.CharacterId, open.NetworkId, open.DeviceId, storyId,
            title, won.Difficulty, won.ChallengeId, now));
    }

    private static BreachStoryOutcome? Problem(PlantedStoryDraft draft) =>
        !NewsTexts.IsValidTitle(draft.Title) ? BreachStoryOutcome.InvalidTitle
        : !NewsTexts.IsValidByline(draft.Byline) ? BreachStoryOutcome.InvalidByline
        : BodyProblem(draft.Body);

    private static BreachStoryOutcome? BodyProblem(string? body) =>
        !NewsTexts.IsValidBody(body) ? BreachStoryOutcome.InvalidBody
        : !PlayerMediaRule.Allows(body!, keptMedia: []) ? BreachStoryOutcome.MediaNotAllowed
        : null;
}
