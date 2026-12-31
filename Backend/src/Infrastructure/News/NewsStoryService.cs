using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>
/// A story is its own stream, started with the identifier the client chose, so a repeated submission collides with
/// the story already created. A save that starts using media tells the media through <see cref="MediaReferences"/>.
/// </summary>
internal sealed class NewsStoryService(
    AttributedSessionFactory sessions,
    MediaReferences mediaReferences,
    TimeProvider timeProvider)
    : INewsStoryService
{
    private static readonly ContentBodyOutcomes<NewsOutcome> BodyOutcomes = new(
        ExternalImage: NewsOutcome.ExternalImage,
        MissingMediaText: NewsOutcome.MissingMediaText,
        InvalidMediaReference: NewsOutcome.InvalidMediaReference,
        TooManyMedia: NewsOutcome.TooManyMedia,
        UnknownMedia: NewsOutcome.UnknownMedia,
        OptionsOnPicture: NewsOutcome.OptionsOnPicture);

    public async Task<NewsStoryPage> GetStoriesAsync(NewsStoryQuery query, CancellationToken cancellationToken = default)
    {
        if (query.NetworkId is not { } networkId)
        {
            return new NewsStoryPage([], 1, 1, 0);
        }

        await using var session = sessions.QuerySession();
        var stories = session.Query<NewsStoryDocument>().Where(story => story.NetworkId == networkId);
        if (query.ActiveAt is { } activeAt)
        {
            stories = stories.ActiveAt(activeAt);
        }

        var page = await stories
            .LatestStartFirst()
            .ToExistingPageAsync(query.PageNumber, NewsStoryQuery.PageSize, cancellationToken);
        return new NewsStoryPage(
            await session.SummarizeAsync([.. page], timeProvider.GetUtcNow(), cancellationToken),
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<NewsStoryDetails?> GetStoryAsync(Guid storyId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is { } story
            ? await ToDetailsAsync(session, story, cancellationToken)
            : null;
    }

    public async Task<NewsResult<NewsStoryDetails>> CreateStoryAsync(Guid storyId, NewsStoryContent content,
        CancellationToken cancellationToken = default)
    {
        if (storyId == Guid.Empty)
        {
            return Failure(NewsOutcome.InvalidStoryId);
        }

        var (invalid, embeds) = Check(content);
        if (invalid is not null)
        {
            return Failure(invalid.Value);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, content, cancellationToken);
        }

        if (await CheckReferencesAsync(session, storyId, content, embeds, current: null, cancellationToken) is { } rejected)
        {
            return Failure(rejected);
        }

        var values = StoredValues.From(content, embeds);
        session.Events.StartStream<NewsStoryDocument>(storyId, new NewsStoryCreated(
            storyId, values.NetworkId, values.AuthorId, values.Title, values.Body, values.StartsAtUtc, values.EndsAtUtc,
            values.HackingDifficulty, values.MediaIds, timeProvider.GetUtcNow()));
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return await AfterLostCreationAsync(storyId, content, NewsOutcome.ConcurrentChange, cancellationToken);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            return await AfterLostCreationAsync(storyId, content, NewsOutcome.StoryIdInUse, cancellationToken);
        }

        return await SavedAsync(session, storyId, cancellationToken);
    }

    /// <summary>
    /// After a creation lost a race: when the same submission committed first, it is answered as a repeated submission.
    /// Two copies of a submission that place media both write to the media's stream, so the later one can fail on that
    /// stream's version before it fails on the story's identifier.
    /// </summary>
    private async Task<NewsResult<NewsStoryDetails>> AfterLostCreationAsync(
        Guid storyId,
        NewsStoryContent content,
        NewsOutcome otherwise,
        CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is { } committed
            ? await RepeatedAsync(query, committed, content, cancellationToken)
            : Failure(otherwise);
    }

    public async Task<NewsResult<NewsStoryDetails>> EditStoryAsync(Guid storyId, long expectedVersion,
        NewsStoryContent content, CancellationToken cancellationToken = default)
    {
        var (invalid, embeds) = Check(content);
        if (invalid is not null)
        {
            return Failure(invalid.Value);
        }

        await using var session = sessions.OpenSession();
        var (missing, stream) = await FetchAsync(session, storyId, expectedVersion, cancellationToken);
        if (stream is null)
        {
            return Failure(missing);
        }

        if (await CheckReferencesAsync(session, storyId, content, embeds, stream.Aggregate, cancellationToken) is { } rejected)
        {
            return Failure(rejected);
        }

        var values = StoredValues.From(content, embeds);
        stream.AppendOne(new NewsStoryEdited(
            storyId, values.NetworkId, values.AuthorId, values.Title, values.Body, values.StartsAtUtc, values.EndsAtUtc,
            values.HackingDifficulty, values.MediaIds, timeProvider.GetUtcNow())
        {
            Byline = content.Byline?.Trim()
        });
        return await session.TrySaveChangesAsync(cancellationToken)
            ? await SavedAsync(session, storyId, cancellationToken)
            : Failure(NewsOutcome.ConcurrentChange);
    }

    public async Task<NewsResult<NewsStoryDetails>> EndPlantedStoryAsync(Guid storyId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (missing, stream) = await FetchAsync(session, storyId, expectedVersion, cancellationToken);
        if (stream is null)
        {
            return Failure(missing);
        }

        var story = stream.Aggregate!;
        var now = NewsStoryTimes.ToStoredPrecision(timeProvider.GetUtcNow());
        if (story.Planting is null || !story.IsActiveOn(story.NetworkId, now))
        {
            return Failure(NewsOutcome.ConcurrentChange);
        }

        stream.AppendOne(new PlantedStoryEnded(storyId, story.NetworkId, EndsAtUtc: now, OccurredAtUtc: now));
        return await session.TrySaveChangesAsync(cancellationToken)
            ? await SavedAsync(session, storyId, cancellationToken)
            : Failure(NewsOutcome.ConcurrentChange);
    }

    public async Task<NewsResult<NewsStoryDetails>> RemoveFakeFlagAsync(Guid storyId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (missing, stream) = await FetchAsync(session, storyId, expectedVersion, cancellationToken);
        if (stream is null)
        {
            return Failure(missing);
        }

        var story = stream.Aggregate!;
        if (story.FakeFlag is null)
        {
            return Failure(NewsOutcome.ConcurrentChange);
        }

        stream.AppendOne(new NewsStoryFlagRemoved(storyId, story.NetworkId, story.Title, timeProvider.GetUtcNow()));
        return await session.TrySaveChangesAsync(cancellationToken)
            ? await SavedAsync(session, storyId, cancellationToken)
            : Failure(NewsOutcome.ConcurrentChange);
    }

    /// <remarks>The media of the earlier text counted as in use all along, so they are still in the library.</remarks>
    public async Task<NewsResult<NewsStoryDetails>> RestoreStoryAsync(Guid storyId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (missing, stream) = await FetchAsync(session, storyId, expectedVersion, cancellationToken);
        if (stream is null)
        {
            return Failure(missing);
        }

        var story = stream.Aggregate!;
        if (story.Hack is not { } earlier)
        {
            return Failure(NewsOutcome.ConcurrentChange);
        }

        stream.AppendOne(new NewsStoryRestored(storyId, story.NetworkId, earlier.Title, earlier.Body, earlier.MediaIds,
            story.Title, timeProvider.GetUtcNow()));
        return await session.TrySaveChangesAsync(cancellationToken)
            ? await SavedAsync(session, storyId, cancellationToken)
            : Failure(NewsOutcome.ConcurrentChange);
    }

    /// <returns>The story to write to at that version, or why there is none.</returns>
    private static async Task<(NewsOutcome Missing, IEventStream<NewsStoryDocument>? Stream)> FetchAsync(
        IDocumentSession session, Guid storyId, long expectedVersion, CancellationToken cancellationToken)
    {
        try
        {
            var stream = await session.Events.FetchForWriting<NewsStoryDocument>(storyId, expectedVersion, cancellationToken);
            return (NewsOutcome.NotFound, stream.Aggregate is null ? null : stream);
        }
        catch (ConcurrencyException)
        {
            return (await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is null
                ? NewsOutcome.NotFound
                : NewsOutcome.ConcurrentChange, null);
        }
    }

    /// <summary>
    /// Checks the content's own rules and its body's pictures and videos, which need no stored data, parsing the body
    /// once.
    /// </summary>
    /// <returns>The first problem, or <see langword="null"/>, and the body's pictures and videos.</returns>
    private static (NewsOutcome? Problem, IReadOnlyList<ContentMediaEmbed> Embeds) Check(NewsStoryContent content)
    {
        if (NewsStoryContentValidator.Validate(content) is { } invalid)
        {
            return (invalid, []);
        }

        var check = ContentBodyMedia.Check(content.Body!, NewsTexts.MaximumMediaPerStory);
        return (BodyOutcomes.Map(check.Problem), check.Embeds);
    }

    /// <summary>
    /// Checks the stored data the content refers to. An edit may keep a network disabled, or an author archived, since
    /// the <paramref name="current"/> story was saved; only a new choice must be enabled and not archived.
    /// </summary>
    private async Task<NewsOutcome?> CheckReferencesAsync(
        IDocumentSession session,
        Guid storyId,
        NewsStoryContent content,
        IReadOnlyList<ContentMediaEmbed> embeds,
        NewsStoryDocument? current,
        CancellationToken cancellationToken)
    {
        if (current?.Byline is null ? content.Byline is not null : !NewsTexts.IsValidByline(content.Byline))
        {
            return NewsOutcome.InvalidByline;
        }

        if (current?.NetworkId != content.NetworkId &&
            await CheckNetworkAsync(session, content.NetworkId, cancellationToken) is { } network)
        {
            return network;
        }

        if (current?.AuthorId != content.AuthorId &&
            await CheckAuthorAsync(session, content.AuthorId, cancellationToken) is { } author)
        {
            return author;
        }

        return BodyOutcomes.Map(await mediaReferences.PlaceAsync(session, MediaUser.News, storyId, embeds,
            current?.MediaIds ?? [], cancellationToken));
    }

    private static async Task<NewsOutcome?> CheckNetworkAsync(IQuerySession session, Guid networkId,
        CancellationToken cancellationToken) =>
        await session.LoadAsync<NetworkDocument>(networkId, cancellationToken) switch
        {
            null => NewsOutcome.UnknownNetwork,
            { IsEnabled: false } => NewsOutcome.NetworkDisabled,
            _ => null
        };

    private static async Task<NewsOutcome?> CheckAuthorAsync(IQuerySession session, Guid authorId,
        CancellationToken cancellationToken) =>
        await session.LoadAsync<CharacterDocument>(authorId, cancellationToken) switch
        {
            null => NewsOutcome.UnknownAuthor,
            { IsArchived: true } => NewsOutcome.AuthorArchived,
            _ => null
        };

    private async Task<NewsResult<NewsStoryDetails>> SavedAsync(IQuerySession session, Guid storyId,
        CancellationToken cancellationToken)
    {
        var saved = await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken);
        return Success(await ToDetailsAsync(session, saved!, cancellationToken));
    }

    private async Task<NewsResult<NewsStoryDetails>> RepeatedAsync(
        IQuerySession session,
        NewsStoryDocument existing,
        NewsStoryContent content,
        CancellationToken cancellationToken)
    {
        var values = StoredValues.From(content, []);
        return existing.NetworkId == values.NetworkId &&
               existing.AuthorId == values.AuthorId &&
               existing.Title == values.Title &&
               existing.Body == values.Body &&
               existing.StartsAtUtc == values.StartsAtUtc &&
               existing.EndsAtUtc == values.EndsAtUtc &&
               existing.HackingDifficulty == values.HackingDifficulty
            ? Success(await ToDetailsAsync(session, existing, cancellationToken))
            : Failure(NewsOutcome.StoryIdInUse);
    }

    private async Task<NewsStoryDetails> ToDetailsAsync(IQuerySession session, NewsStoryDocument story,
        CancellationToken cancellationToken)
    {
        var network = await session.LoadAsync<NetworkDocument>(story.NetworkId, cancellationToken);
        Guid[] mediaIds = [.. story.MediaIds.Union(story.Hack?.MediaIds ?? [])];
        var media = mediaIds.Length == 0
            ? []
            : (await session.LoadManyAsync<MediaDocument>(cancellationToken, mediaIds)).ToDictionary(item => item.Id);
        NewsStoryHacker[] hackers = story.Hack?.Hackers ?? [];
        Guid[] hackerIds =
        [
            .. hackers.Select(hacker => hacker.CharacterId),
            .. story.Planting is { } planted ? [planted.HackerId] : Array.Empty<Guid>()
        ];
        var characters = await session.DescribeCharactersAsync(
            [story.AuthorId, .. hackerIds, .. story.FakeFlag is { } flag ? [flag.CharacterId] : Array.Empty<Guid>()],
            cancellationToken);
        var savedByHackerId = Array.Find(hackerIds, id => id.ToString("D") == story.SavedBy);
        var administrators = await AdministratorNames.LoadAsync(
            session, [story.SavedBy, .. media.Values.Select(item => item.UploadedBy)], cancellationToken);
        return new NewsStoryDetails(
            story.Id,
            network is null
                ? new NewsNetwork(story.NetworkId, false, null, false)
                : new NewsNetwork(network.Id, true, network.Name, network.IsEnabled),
            characters[story.AuthorId],
            story.Title,
            story.Body,
            story.StartsAtUtc,
            story.EndsAtUtc,
            story.HackingDifficulty,
            NewsStoryTimes.StatusAt(story.StartsAtUtc, story.EndsAtUtc, timeProvider.GetUtcNow()),
            [.. mediaIds.Where(media.ContainsKey).Select(id => media[id].ToSummary(administrators))],
            story.SavedAtUtc,
            savedByHackerId == Guid.Empty
                ? administrators.Describe(story.SavedBy)
                : characters[savedByHackerId].Name ?? story.SavedBy,
            story.Version,
            story.Hack is not { } hack
                ? null
                : new NewsStoryHack(hack.Title, hack.Body,
                    [.. hackers.Select(hacker => new NewsStoryHackerChange(characters[hacker.CharacterId], hacker.ChangedAtUtc))]),
            story.Byline,
            story.Planting is not { } planting
                ? null
                : new NewsStoryPlanting(characters[planting.HackerId], planting.PlantedAtUtc, planting.Difficulty,
                    planting.HackerLevel),
            story.FakeFlag is not { } fakeFlag
                ? null
                : new NewsStoryFlag(characters[fakeFlag.CharacterId], fakeFlag.FlaggedAtUtc));
    }

    private static NewsResult<NewsStoryDetails> Success(NewsStoryDetails details) =>
        NewsResults.Success(details);

    private static NewsResult<NewsStoryDetails> Failure(NewsOutcome outcome) =>
        NewsResults.Failure<NewsStoryDetails>(outcome);

    /// <summary>The values a save stores: the title trimmed, the body as typed, and both times in UTC.</summary>
    private sealed record StoredValues(
        Guid NetworkId,
        Guid AuthorId,
        string Title,
        string Body,
        DateTimeOffset StartsAtUtc,
        DateTimeOffset EndsAtUtc,
        int HackingDifficulty,
        Guid[] MediaIds)
    {
        public static StoredValues From(NewsStoryContent content, IReadOnlyList<ContentMediaEmbed> embeds) =>
            new(content.NetworkId,
                content.AuthorId,
                content.Title!.Trim(),
                content.Body!,
                NewsStoryTimes.ToStoredPrecision(content.StartsAt),
                NewsStoryTimes.ToStoredPrecision(content.EndsAt),
                content.HackingDifficulty,
                [.. embeds.Select(embed => embed.MediaId).Distinct()]);
    }
}
