using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <summary>
/// The one Markdown dialect of content bodies: CommonMark with raw HTML turned into text. The backend's checks and every
/// renderer parse with it, so an image the checks never saw cannot appear in rendered content.
/// </summary>
public static class ContentMarkdown
{
    public static MarkdownPipeline Pipeline { get; } = new MarkdownPipelineBuilder().DisableHtml().Build();

    /// <summary>
    /// Never refuses a body. Markdown nested too deeply to parse is read as plain text, and a line such as
    /// <c>[Label]: value</c>, which CommonMark hides as the address of a link, stays text unless a picture or a
    /// <c>[text][label]</c> link uses it.
    /// </summary>
    public static MarkdownDocument Parse(string body)
    {
        try
        {
            var document = Markdown.Parse(body, Pipeline);
            var hidden = HiddenLabels(document);
            return hidden.Length == 0 ? document : Markdown.Parse(Escape(body, hidden), Pipeline);
        }
        catch (ArgumentException exception) when (exception is not ArgumentNullException)
        {
            // Markdig has no exception of its own for its nesting limit.
            return PlainText(body);
        }
    }

    /// <returns>Where the labelled lines that nothing uses start, in document order.</returns>
    private static int[] HiddenLabels(MarkdownDocument document)
    {
        var used = document.Descendants<LinkInline>()
            .Where(link => link.IsImage || !link.IsShortcut)
            .Select(link => link.Reference)
            .ToHashSet();
        return
        [
            .. document.Descendants<LinkReferenceDefinition>()
                .Where(definition => !used.Contains(definition))
                .Select(definition => definition.Span.Start)
                .Order()
        ];
    }

    private static string Escape(string body, int[] positions)
    {
        var escaped = new StringBuilder(body);
        foreach (var position in positions.Reverse())
        {
            escaped.Insert(position, '\\');
        }

        return escaped.ToString();
    }

    private static MarkdownDocument PlainText(string body)
    {
        var inlines = new ContainerInline();
        foreach (var line in body.ReplaceLineEndings("\n").Split('\n'))
        {
            if (inlines.LastChild is not null)
            {
                inlines.AppendChild(new LineBreakInline { IsHard = true });
            }

            inlines.AppendChild(new LiteralInline(line));
        }

        return [new ParagraphBlock { Inline = inlines }];
    }
}
