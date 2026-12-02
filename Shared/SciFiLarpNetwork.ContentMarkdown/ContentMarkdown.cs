using Markdig;
using Markdig.Syntax;

namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <summary>
/// The one Markdown dialect of content bodies: CommonMark with raw HTML turned into text. The backend's checks and every
/// renderer parse with it, so an image the checks never saw cannot appear in rendered content.
/// </summary>
public static class ContentMarkdown
{
    public static MarkdownPipeline Pipeline { get; } = new MarkdownPipelineBuilder().DisableHtml().Build();

    public static MarkdownDocument Parse(string body) => Markdown.Parse(body, Pipeline);
}
