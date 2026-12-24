using Marten;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>The queries and the read model that the administrators' lists and the player feed share.</summary>
internal static class NewsStorySummaries
{
    extension(IQueryable<NewsStoryDocument> stories)
    {
        public IQueryable<NewsStoryDocument> ActiveAt(DateTimeOffset time)
        {
            var stored = NewsStoryTimes.ToStoredPrecision(time);
            return stories.Where(story => story.StartsAtUtc <= stored && story.EndsAtUtc > stored);
        }

        public IQueryable<NewsStoryDocument> LatestStartFirst() =>
            stories.OrderByDescending(story => story.StartsAtUtc).ThenByDescending(story => story.Id);
    }

    extension(IQuerySession session)
    {
        /// <summary>The stories in the given order, each with its author as shown now.</summary>
        public async Task<IReadOnlyList<NewsStorySummary>> SummarizeAsync(IReadOnlyCollection<NewsStoryDocument> stories,
            DateTimeOffset now, CancellationToken cancellationToken)
        {
            var authors = await LoadAuthorsAsync(session, stories.Select(story => story.AuthorId), cancellationToken);
            return [.. stories.Select(story => Summarize(story, Describe(authors, story.AuthorId), now))];
        }

        public async Task<NewsCharacter> DescribeAuthorAsync(Guid authorId, CancellationToken cancellationToken) =>
            Describe(await LoadAuthorsAsync(session, [authorId], cancellationToken), authorId);
    }

    private static async Task<IReadOnlyDictionary<Guid, CharacterDocument>> LoadAuthorsAsync(
        IQuerySession session,
        IEnumerable<Guid> authorIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. authorIds.Distinct()];
        return ids.Length == 0
            ? new Dictionary<Guid, CharacterDocument>()
            : (await session.LoadManyAsync<CharacterDocument>(cancellationToken, ids)).ToDictionary(character => character.Id);
    }

    private static NewsStorySummary Summarize(NewsStoryDocument story, NewsCharacter author, DateTimeOffset now) =>
        new(story.Id,
            story.NetworkId,
            author,
            DisplayAuthor: author.Name,
            story.Title,
            story.StartsAtUtc,
            story.EndsAtUtc,
            NewsStoryTimes.StatusAt(story.StartsAtUtc, story.EndsAtUtc, now));

    private static NewsCharacter Describe(IReadOnlyDictionary<Guid, CharacterDocument> authors, Guid authorId) =>
        authors.TryGetValue(authorId, out var author)
            ? new NewsCharacter(authorId, true, author.Number, author.Name, author.IsArchived)
            : new NewsCharacter(authorId, false, null, null, false);
}
