using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Api.PlayerLive;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <summary>Builds the Siren representations of the news a character reads (WEBFORM-36).</summary>
internal sealed class NewsFeedResources(IApplicationText text, string pathBase)
{
    private const string FeedRoute = "/api/v1/device/news";

    public static CharacterFeature Feature { get; } = new(SirenRelations.NewsFeed, FeedRoute, "newsFeed.title");

    private string FeedPath => $"{pathBase}{FeedRoute}";

    public SirenEntity<NewsFeedProperties> Feed(NewsFeed feed) =>
        new()
        {
            Class = ["news-feed", "collection"],
            Properties = new NewsFeedProperties(feed.UnreadCount, feed.NextChangeInSeconds),
            Entities = [.. feed.Stories.Select(Headline)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = FeedPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" },
                new SirenLink { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{PlayerHub.Path}" }
            ]
        };

    public SirenEntity<NewsFeedStoryProperties> Story(NewsFeedStory item) =>
        new()
        {
            Class = ["news-story"],
            Properties = new NewsFeedStoryProperties(item.Story.StoryId, item.Story.Title, item.Story.DisplayAuthor,
                item.Story.StartsAtUtc, item.IsRead, item.Version, ContentBlockProperties.From(item.BodyBlocks)),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = StoryPath(item.Story.StoryId) },
                new SirenLink { Rel = [SirenRelations.NewsFeed], Href = FeedPath },
                PlayerMediaLinks.Content(pathBase)
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "mark-read",
                    Href = $"{StoryPath(item.Story.StoryId)}/read",
                    Method = "POST",
                    Type = "application/json",
                    Title = text.GetLocalizedText("mailbox.markRead"),
                    Fields = [new SirenField { Name = "version", Type = "hidden" }]
                }
            ]
        };

    private SirenSubEntity Headline(NewsFeedItem item) =>
        new()
        {
            Rel = ["item"],
            Class = ["news-story"],
            Href = StoryPath(item.Story.StoryId),
            Properties = SirenJson.ToElement(new NewsHeadlineProperties(item.Story.StoryId, item.Story.Title,
                item.Story.DisplayAuthor, item.Story.StartsAtUtc, item.IsRead, item.Version))
        };

    private string StoryPath(Guid storyId) => $"{FeedPath}/{storyId:D}";
}
