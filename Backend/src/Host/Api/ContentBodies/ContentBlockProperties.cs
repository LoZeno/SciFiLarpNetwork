using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Api.ContentBodies;

/// <summary>
/// One block of a formatted text, as the web client draws it. The client never sees Markdown or HTML to interpret:
/// raw HTML and links arrive as text, and media only as a library identifier.
/// </summary>
/// <param name="Type"><c>text</c>, <c>rule</c>, <c>media</c> or <c>problem</c>.</param>
/// <param name="Indent">How many list or quote levels the block sits in.</param>
/// <param name="HeadingLevel">For text: 1 to 6 for a heading, 0 for other text.</param>
/// <param name="Marker">For text: the list marker; empty outside lists.</param>
/// <param name="Inlines">For text: its runs.</param>
/// <param name="MediaId">For media: the library identifier.</param>
/// <param name="MediaKind">For media: <c>picture</c> or <c>video</c>.</param>
/// <param name="MediaText">For media: the text for people who cannot see it.</param>
/// <param name="VideoOptions">For a video: <c>autoplay</c>, <c>loop</c> and <c>controls</c>, when set.</param>
/// <param name="ProblemCode">For a problem: the error code that says what is wrong.</param>
public sealed record ContentBlockProperties(
    string Type,
    int Indent,
    int? HeadingLevel = null,
    string? Marker = null,
    IReadOnlyList<ContentInlineProperties>? Inlines = null,
    Guid? MediaId = null,
    string? MediaKind = null,
    string? MediaText = null,
    IReadOnlyList<string>? VideoOptions = null,
    string? ProblemCode = null)
{
    public static IReadOnlyList<ContentBlockProperties> From(IEnumerable<ContentBlock> blocks) => [.. blocks.Select(From)];

    private static ContentBlockProperties From(ContentBlock block) =>
        block switch
        {
            ContentTextBlock text => new ContentBlockProperties("text", text.Indent, text.HeadingLevel, text.Marker,
                [.. text.Inlines.Select(run => new ContentInlineProperties(run.Text, run.IsBold, run.IsItalic, run.IsCode))]),
            ContentRuleBlock => new ContentBlockProperties("rule", block.Indent),
            ContentMediaBlock { Kind: ContentMediaKind.Video } video => new ContentBlockProperties("media", video.Indent,
                MediaId: video.MediaId, MediaKind: "video", MediaText: video.Text, VideoOptions: OptionNames(video.Options)),
            ContentMediaBlock picture => new ContentBlockProperties("media", picture.Indent,
                MediaId: picture.MediaId, MediaKind: "picture", MediaText: picture.Text),
            ContentProblemBlock problem => new ContentBlockProperties("problem", problem.Indent,
                ProblemCode: problem.Problem == ContentBlockProblem.ExternalImage ? "errors.externalImage" : "errors.unknownMedia"),
            _ => throw new ArgumentOutOfRangeException(nameof(block), block, "Unknown content block.")
        };

    private static string[] OptionNames(ContentVideoOptions options) =>
    [
        .. new[] { ContentVideoOptions.Autoplay, ContentVideoOptions.Loop, ContentVideoOptions.Controls }
            .Where(option => options.HasFlag(option))
            .Select(option => option.ToString().ToLowerInvariant())
    ];
}
