using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// A change writes to the story and to the breach in one commit, so it is never saved over a version the hacker did not read,
/// nor at the same moment as the end of its breach. One that loses the commit is decided again from the start.
/// </summary>
internal sealed class BreachNewsService(
    AttributedSessionFactory sessions,
    IContentBlockService contentBlocks,
    BreachStoryRequests requests,
    MediaReferences mediaReferences,
    TimeProvider timeProvider) : IBreachNewsService
{
    private const string Action = "breach/change-story";

    private static readonly ContentBodyOutcomes<BreachStoryOutcome> BodyOutcomes = new(
        ExternalImage: BreachStoryOutcome.MediaNotAllowed,
        MissingMediaText: BreachStoryOutcome.MissingMediaText,
        InvalidMediaReference: BreachStoryOutcome.InvalidMediaReference,
        TooManyMedia: BreachStoryOutcome.TooManyMedia,
        UnknownMedia: BreachStoryOutcome.UnknownMedia,
        OptionsOnPicture: BreachStoryOutcome.OptionsOnPicture);

    public async Task<BreachNews?> GetNewsAsync(OpenBreach breach, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var active = await ActiveNews.ListAsync(session, breach.NetworkId, now, cancellationToken);
        return new BreachNews(await DescribeAsync(session, open, active.Stories, now, cancellationToken),
            active.NextChangeInSeconds);
    }

    public async Task<BreachStoryResult<BreachStoryDetails>> GetStoryAsync(OpenBreach breach, Guid storyId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return new(BreachStoryOutcome.BreachEnded);
        }

        var now = timeProvider.GetUtcNow();
        if (await ActiveNews.FindAsync(session, breach.NetworkId, storyId, now, cancellationToken) is not { } story)
        {
            return new(BreachStoryOutcome.NotFound);
        }

        var described = await DescribeAsync(session, open, [story], now, cancellationToken);
        return new(BreachStoryOutcome.Succeeded, new BreachStoryDetails(described[0], story.Body,
            await contentBlocks.BuildAsync(story.Body, cancellationToken)));
    }

    public async Task<BreachStoryResult<SavedBreachStory>> ChangeStoryAsync(OpenBreach breach, Guid storyId, Guid requestId,
        BreachStoryChange change, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new(BreachStoryOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(breach.CharacterId, Action, requestId, new { breach.BreachId, storyId, change });
        return await BreachStoryRequests.RepeatedAsync(
            () => TryChangeAsync(breach, storyId, request, change, cancellationToken));
    }

    public Task<BreachStoryResult<ClosedBreachStoryRequest>> CloseRequestAsync(OpenBreach breach, Guid requestId,
        CancellationToken cancellationToken = default) =>
        requests.CloseAsync(breach, Action, requestId, cancellationToken);

    public async Task<BreachStoryResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(OpenBreach breach, Guid storyId,
        string? body, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return new(BreachStoryOutcome.BreachEnded);
        }

        var story = await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken);
        return (Refusal(open, breach, story) ?? CheckBody(body, story!.MediaIds).Problem) is { } refusal
            ? new(refusal)
            : new(BreachStoryOutcome.Succeeded, await contentBlocks.BuildAsync(body!, cancellationToken));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<BreachStoryResult<SavedBreachStory>?> TryChangeAsync(OpenBreach breach, Guid storyId,
        ClientRequest request, BreachStoryChange change, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        if (await BreachStoryRequests.FindAnswerAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        var breachStream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (!breachStream.Aggregate.IsStillOpen(breach))
        {
            return new(BreachStoryOutcome.BreachEnded);
        }

        var storyStream = await session.Events.FetchForWriting<NewsStoryDocument>(storyId, cancellationToken);
        var story = storyStream.Aggregate;
        if (Refusal(breachStream.Aggregate, breach, story) is { } refusal)
        {
            return new(refusal);
        }

        if (story!.PlayerVersion != change.ExpectedVersion)
        {
            // Another copy of this request may have made that change after its id was looked up.
            return await BreachStoryRequests.FindAnswerAsync(session, request, cancellationToken)
                   ?? new(BreachStoryOutcome.ChangedSinceRead);
        }

        var (invalid, embeds) = NewsTexts.IsValidTitle(change.Title)
            ? CheckBody(change.Body, story.MediaIds)
            : (BreachStoryOutcome.InvalidTitle, []);
        if (invalid is { } problem)
        {
            return new(problem);
        }

        var title = change.Title!.Trim();
        var isChanged = title != story.Title || change.Body != story.Body;
        if (isChanged)
        {
            if (BodyOutcomes.Map(await mediaReferences.PlaceAsync(session, MediaUser.News, storyId, embeds, story.MediaIds,
                    cancellationToken)) is { } unplaced)
            {
                return new(unplaced);
            }

            AppendChange(breachStream, storyStream, title, change.Body!, embeds);
        }

        return await requests.TrySaveAsync(session, request,
            new SavedClientRequest(storyId, isChanged ? story.Version + 1 : story.PlayerVersion), cancellationToken);
    }

    private void AppendChange(IEventStream<BreachDocument> breachStream, IEventStream<NewsStoryDocument> storyStream,
        string title, string body, IReadOnlyList<ContentMediaEmbed> embeds)
    {
        var open = breachStream.Aggregate!;
        var story = storyStream.Aggregate!;
        var now = timeProvider.GetUtcNow();
        storyStream.AppendOne(new NewsStoryHacked(story.Id, story.NetworkId, open.CharacterId, title, body,
            [.. embeds.Select(embed => embed.MediaId).Distinct()], now));
        breachStream.AppendOne(new BreachStoryChanged(open.BreachId, open.CharacterId, open.NetworkId, open.DeviceId,
            story.Id, story.Title, title, now));
    }

    private BreachStoryOutcome? Refusal(BreachDocument open, OpenBreach breach, NewsStoryDocument? story) =>
        story is null || !story.IsActiveOn(breach.NetworkId, timeProvider.GetUtcNow()) ? BreachStoryOutcome.NotFound
        : !open.CanChange(story) ? BreachStoryOutcome.Locked
        : null;

    /// <returns>The first problem, or the body's media when it has none.</returns>
    private static (BreachStoryOutcome? Problem, IReadOnlyList<ContentMediaEmbed> Embeds) CheckBody(string? body,
        Guid[] keptMedia)
    {
        if (!NewsTexts.IsValidBody(body))
        {
            return (BreachStoryOutcome.InvalidBody, []);
        }

        if (!PlayerMediaRule.Allows(body!, keptMedia))
        {
            return (BreachStoryOutcome.MediaNotAllowed, []);
        }

        var check = ContentBodyMedia.Check(body!, NewsTexts.MaximumMediaPerStory);
        return (BodyOutcomes.Map(check.Problem), check.Embeds);
    }

    private static async Task<IReadOnlyList<BreachStory>> DescribeAsync(IQuerySession session, BreachDocument open,
        IReadOnlyCollection<NewsStoryDocument> stories, DateTimeOffset now, CancellationToken cancellationToken) =>
    [
        .. stories.Zip(await session.SummarizeAsync(stories, now, cancellationToken), (story, summary) =>
            new BreachStory(story.Id, story.Title, summary.DisplayAuthor, story.StartsAtUtc, !open.CanChange(story),
                story.HackingDifficulty, story.PlayerVersion, summary.IsFlaggedAsFake))
    ];
}
