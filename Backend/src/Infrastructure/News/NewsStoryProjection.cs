using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>
/// Creation and every administrator's edit carry all the story's values, so each replaces the document. A hacker's change
/// carries only the text, and marks the story until an administrator writes its text again (WEBFORM-14). A flag stays through
/// all of them until an administrator removes it (SPEC-71).
/// </summary>
public partial class NewsStoryProjection : SingleStreamProjection<NewsStoryDocument, Guid>
{
    public NewsStoryProjection()
    {
        IncludeType<NewsStoryCreated>();
        IncludeType<NewsStoryEdited>();
        IncludeType<NewsStoryHacked>();
        IncludeType<NewsStoryRestored>();
        IncludeType<NewsStoryPlanted>();
        IncludeType<PlantedStoryEnded>();
        IncludeType<NewsStoryFlagged>();
        IncludeType<NewsStoryFlagRemoved>();
    }

    public override NewsStoryDocument? Evolve(NewsStoryDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            NewsStoryCreated created => new NewsStoryDocument(
                created.StoryId,
                created.NetworkId,
                created.AuthorId,
                created.Title,
                created.Body,
                created.StartsAtUtc,
                created.EndsAtUtc,
                created.HackingDifficulty,
                [.. created.MediaIds],
                created.OccurredAtUtc,
                e.UserName),
            NewsStoryPlanted planted => new NewsStoryDocument(
                planted.StoryId,
                planted.NetworkId,
                planted.CharacterId,
                planted.Title,
                planted.Body,
                planted.StartsAtUtc,
                planted.EndsAtUtc,
                planted.HackingDifficulty,
                MediaIds: [],
                planted.OccurredAtUtc,
                e.UserName)
            {
                Byline = planted.Byline,
                Planting = new PlantedNews(planted.CharacterId, planted.OccurredAtUtc, planted.ChallengeDifficulty,
                    planted.HackerLevel)
            },
            PlantedStoryEnded ended when snapshot is not null => snapshot with
            {
                EndsAtUtc = ended.EndsAtUtc,
                VersionBeforeFlagging = null,
                SavedAtUtc = ended.OccurredAtUtc,
                SavedBy = e.UserName
            },
            NewsStoryEdited edited when snapshot is not null => snapshot with
            {
                NetworkId = edited.NetworkId,
                AuthorId = edited.AuthorId,
                Byline = edited.Byline,
                Title = edited.Title,
                Body = edited.Body,
                StartsAtUtc = edited.StartsAtUtc,
                EndsAtUtc = edited.EndsAtUtc,
                HackingDifficulty = edited.HackingDifficulty,
                MediaIds = [.. edited.MediaIds],
                SavedAtUtc = edited.OccurredAtUtc,
                SavedBy = e.UserName,
                VersionBeforeFlagging = null,
                Hack = edited.Title == snapshot.Title && edited.Body == snapshot.Body ? snapshot.Hack : null
            },
            NewsStoryHacked hacked when snapshot is not null => snapshot with
            {
                Title = hacked.Title,
                Body = hacked.Body,
                MediaIds = [.. hacked.MediaIds],
                SavedAtUtc = hacked.OccurredAtUtc,
                SavedBy = e.UserName,
                VersionBeforeFlagging = null,
                Hack = Marked(snapshot, hacked)
            },
            NewsStoryRestored restored when snapshot is not null => snapshot with
            {
                Title = restored.Title,
                Body = restored.Body,
                MediaIds = [.. restored.MediaIds],
                SavedAtUtc = restored.OccurredAtUtc,
                SavedBy = e.UserName,
                VersionBeforeFlagging = null,
                Hack = null
            },
            NewsStoryFlagged flagged when snapshot is not null => snapshot with
            {
                FakeFlag = new FakeNewsFlag(flagged.CharacterId, flagged.OccurredAtUtc),
                VersionBeforeFlagging = snapshot.VersionBeforeFlagging ?? e.Version - 1
            },
            NewsStoryFlagRemoved when snapshot is not null => snapshot with
            {
                FakeFlag = null,
                VersionBeforeFlagging = snapshot.VersionBeforeFlagging ?? e.Version - 1
            },
            _ => snapshot
        };

    private static HackedNewsText Marked(NewsStoryDocument story, NewsStoryHacked hacked)
    {
        var mark = story.Hack ?? new HackedNewsText(story.Title, story.Body, story.MediaIds, []);
        return mark with
        {
            Hackers =
            [
                new NewsStoryHacker(hacked.CharacterId, hacked.OccurredAtUtc),
                .. mark.Hackers.Where(hacker => hacker.CharacterId != hacked.CharacterId)
            ]
        };
    }
}
