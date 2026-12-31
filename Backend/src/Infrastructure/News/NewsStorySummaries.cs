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
            var authors = await session.DescribeCharactersAsync(stories.Select(story => story.AuthorId), cancellationToken);
            return [.. stories.Select(story => Summarize(story, authors[story.AuthorId], now))];
        }

        /// <summary>Each character as shown now, also those that cannot be found.</summary>
        public async Task<IReadOnlyDictionary<Guid, NewsCharacter>> DescribeCharactersAsync(IEnumerable<Guid> characterIds,
            CancellationToken cancellationToken)
        {
            Guid[] ids = [.. characterIds.Distinct()];
            var known = ids.Length == 0
                ? []
                : (await session.LoadManyAsync<CharacterDocument>(cancellationToken, ids))
                    .ToDictionary(character => character.Id);
            return ids.ToDictionary(id => id, id => Describe(known, id));
        }
    }

    private static NewsStorySummary Summarize(NewsStoryDocument story, NewsCharacter author, DateTimeOffset now) =>
        new(story.Id,
            story.NetworkId,
            author,
            DisplayAuthor: story.Byline ?? author.Name,
            story.Title,
            story.StartsAtUtc,
            story.EndsAtUtc,
            NewsStoryTimes.StatusAt(story.StartsAtUtc, story.EndsAtUtc, now),
            IsChangedByHacker: story.Hack is not null,
            IsPlanted: story.Planting is not null,
            IsFlaggedAsFake: story.FakeFlag is not null);

    private static NewsCharacter Describe(Dictionary<Guid, CharacterDocument> characters, Guid characterId) =>
        characters.TryGetValue(characterId, out var character)
            ? new NewsCharacter(characterId, true, character.Number, character.Name, character.IsArchived)
            : new NewsCharacter(characterId, false, null, null, false);
}
