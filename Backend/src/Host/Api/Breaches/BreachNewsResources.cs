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

    private string PlantingPath => $"{NewsPath}/planting";

    /// <param name="offersPlanting">Whether this hacker may plant a story.</param>
    public SirenEntity<BreachNewsProperties> News(BreachNews news, bool offersPlanting) =>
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
                        story.DisplayAuthor, story.StartsAtUtc, story.Version, story.IsFlaggedAsFake))
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = NewsPath },
                BreachLink(),
                .. offersPlanting
                    ?
                    [
                        new SirenLink
                        {
                            Rel = [SirenRelations.BreachPlanting],
                            Href = PlantingPath,
                            Title = text.GetLocalizedText("breach.plantStory")
                        }
                    ]
                    : Array.Empty<SirenLink>()
            ]
        };

    public SirenEntity<BreachPlantingProperties> Planting(BreachPlanting planting) =>
        new()
        {
            Class = ["breach-planting"],
            Properties = new BreachPlantingProperties(planting.TargetId, planting.IsLocked,
                showsLevels && planting.IsLocked ? planting.Level : null, NewsTexts.MaximumTitleLength,
                NewsTexts.MaximumBodyLength, NewsTexts.MaximumBylineLength),
            Links = [new SirenLink { Rel = ["self"], Href = PlantingPath }, NewsLink(), BreachLink()],
            Actions = planting.IsLocked
                ? null
                :
                [
                    actions.Post("plant-story", $"{PlantingPath}/stories", "breach.plantStory",
                        new SirenField { Name = "requestId", Type = "hidden" },
                        TextField("title", "news.title"),
                        TextField("byline", "news.byline"),
                        TextField("body", "news.body")),
                    .. EditorActions(PlantingPath, PlantingPath)
                ]
        };

    public SirenEntity<BreachStoryProperties> Story(BreachStoryDetails details)
    {
        var story = details.Story;
        return new()
        {
            Class = ["breach-story"],
            Properties = new BreachStoryProperties(story.StoryId, story.Title, story.DisplayAuthor, story.StartsAtUtc,
                story.IsLocked, showsLevels && story.IsLocked ? story.Level : null, story.Version, story.IsFlaggedAsFake,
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
            TextField("title", "news.title", story.Title),
            TextField("body", "news.body", body)),
        .. EditorActions(StoryPath(story.StoryId), NewsPath)
    ];

    /// <param name="previewPath">What the preview of the body belongs to.</param>
    /// <param name="requestsPath">What the client request ids belong to.</param>
    private SirenAction[] EditorActions(string previewPath, string requestsPath) =>
    [
        actions.Post("preview-body", $"{previewPath}/body-preview", "contentEditor.preview", TextField("body", "news.body")),
        actions.Post("close-request", $"{requestsPath}/closed-requests", "common.close",
            new SirenField { Name = "requestId", Type = "hidden" })
    ];

    private SirenField TextField(string name, string titleKey, string? value = null) =>
        new()
        {
            Name = name,
            Type = "text",
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };

    private string StoryPath(Guid storyId) => $"{NewsPath}/{storyId:D}";

    private SirenLink NewsLink() => new() { Rel = [SirenRelations.BreachNews], Href = NewsPath };

    private SirenLink BreachLink() => new() { Rel = [SirenRelations.Breach], Href = BreachPath };

    private SirenLink MediaContentLink() =>
        new() { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" };
}
