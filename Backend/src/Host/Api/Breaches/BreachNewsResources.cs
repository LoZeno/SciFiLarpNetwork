using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren representations of the news of a breached network (WEBFORM-14).</summary>
/// <param name="showsLevels">Whether hackers see the levels of locks as numbers.</param>
internal sealed class BreachNewsResources(IApplicationText text, string pathBase, bool showsLevels)
{
    private readonly BreachActions actions = new(text);

    private string BreachPath => $"{new DeviceResources(text, pathBase).DevicePath}/breach";

    private string NewsPath => $"{BreachPath}/news";

    public SirenEntity<BreachNewsProperties> News(BreachNews news) =>
        new()
        {
            Class = ["breach-news", "collection"],
            Properties = new BreachNewsProperties(news.NextChangeInSeconds),
            Entities =
            [
                .. news.Stories.Select(story => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["breach-story"],
                    Href = StoryPath(story.StoryId),
                    Properties = SirenJson.ToElement(new BreachHeadlineProperties(story.StoryId, story.Title,
                        story.DisplayAuthor, story.StartsAtUtc, story.Version))
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = NewsPath }, BreachLink()]
        };

    public SirenEntity<BreachStoryProperties> Story(BreachStoryDetails details)
    {
        var story = details.Story;
        return new()
        {
            Class = ["breach-story"],
            Properties = new BreachStoryProperties(story.StoryId, story.Title, story.DisplayAuthor, story.StartsAtUtc,
                story.IsLocked, showsLevels && story.IsLocked ? story.Level : null, story.Version,
                ContentBlockProperties.From(details.BodyBlocks), story.IsLocked ? null : details.Body,
                NewsTexts.MaximumTitleLength, NewsTexts.MaximumBodyLength),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = StoryPath(story.StoryId) },
                NewsLink(),
                BreachLink(),
                MediaContentLink()
            ],
            Actions = story.IsLocked ? null : ChangeActions(story, details.Body)
        };
    }

    public SirenEntity<SavedBreachStoryProperties> Saved(SavedBreachStory saved) =>
        new()
        {
            Class = ["saved-breach-story"],
            Properties = new SavedBreachStoryProperties(saved.StoryId, saved.Version),
            Links = [new SirenLink { Rel = ["self"], Href = StoryPath(saved.StoryId) }, NewsLink()]
        };

    public SirenEntity<ClosedBreachStoryRequestProperties> Closed(ClosedBreachStoryRequest closed) =>
        new()
        {
            Class = ["closed-request"],
            Properties = new ClosedBreachStoryRequestProperties(closed.FirstResult is not null, closed.FirstResult?.StoryId,
                closed.FirstResult?.Version),
            Links = [NewsLink()]
        };

    public SirenEntity<ContentPreviewProperties> Preview(IReadOnlyList<ContentBlock> blocks) =>
        new()
        {
            Class = ["content-preview"],
            Properties = new ContentPreviewProperties(ContentBlockProperties.From(blocks)),
            Links = [NewsLink(), MediaContentLink()]
        };

    private SirenAction[] ChangeActions(BreachStory story, string body) =>
    [
        actions.Post("change-story", $"{StoryPath(story.StoryId)}/changes", "breach.changeStory",
            new SirenField { Name = "requestId", Type = "hidden" },
            new SirenField { Name = "version", Type = "hidden", Value = SirenJson.ToElement(story.Version) },
            new SirenField
            {
                Name = "title",
                Type = "text",
                Title = text.GetLocalizedText("news.title"),
                Value = SirenJson.ToElement(story.Title)
            },
            new SirenField
            {
                Name = "body",
                Type = "text",
                Title = text.GetLocalizedText("news.body"),
                Value = SirenJson.ToElement(body)
            }),
        actions.Post("preview-body", $"{StoryPath(story.StoryId)}/body-preview", "contentEditor.preview",
            new SirenField { Name = "body", Type = "text", Title = text.GetLocalizedText("news.body") }),
        actions.Post("close-request", $"{NewsPath}/closed-requests", "common.close",
            new SirenField { Name = "requestId", Type = "hidden" })
    ];

    private string StoryPath(Guid storyId) => $"{NewsPath}/{storyId:D}";

    private SirenLink NewsLink() => new() { Rel = [SirenRelations.BreachNews], Href = NewsPath };

    private SirenLink BreachLink() => new() { Rel = [SirenRelations.Breach], Href = BreachPath };

    private SirenLink MediaContentLink() =>
        new() { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" };
}
