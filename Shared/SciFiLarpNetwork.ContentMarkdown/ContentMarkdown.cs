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
    public static MarkdownPipeline Pipeline { get; } = new MarkdownPipelineBuilder().DisableHtml().UsePreciseSourceLocation().Build();

    /// <summary>Keeps a body made to need a pass for every line from costing the square of its length.</summary>
    private const int MostPasses = 10;

    /// <summary>
    /// Never refuses a body. Markdown nested too deeply to parse is read as plain text, and a line such as
    /// <c>[Label]: value</c>, which CommonMark hides as the address of a link, stays text unless a picture or a
    /// <c>[text][label]</c> link uses it. A bracket that is never closed stays text too.
    /// </summary>
    /// <remarks>
    /// The backend stores the plain text of contact notes when they are saved. A change to the text this reads from a body
    /// needs the backend's contact list projection rebuilt, or the list and its search keep the old text.
    /// </remarks>
    public static MarkdownDocument Parse(string body) => ParseWithSource(body).Document;

    /// <summary>
    /// Also returns the text the document was read from, which its spans point into: <paramref name="body"/>, with lines such as
    /// <c>[Label]: value</c> escaped where they are text.
    /// </summary>
    internal static (MarkdownDocument Document, string Source) ParseWithSource(string body)
    {
        var (document, source) = ParseLabelledLines(body);
        return (KeepOpenBrackets(document), source);
    }

    /// <summary>
    /// Showing one line can make the parser read the lines below it as definitions, so this repeats until none is hidden.
    /// </summary>
    private static (MarkdownDocument Document, string Source) ParseLabelledLines(string body)
    {
        var shown = body;
        for (var pass = 0; pass < MostPasses; pass++)
        {
            if (ParseWithinNestingLimit(shown) is not { } document)
            {
                return (PlainText(body), body);
            }

            var used = document.Descendants<LinkInline>()
                .Where(link => link.IsImage || !link.IsShortcut)
                .Select(link => link.Reference)
                .ToHashSet();
            var definitions = document.Descendants<LinkReferenceDefinition>().ToLookup(used.Contains);
            if (!definitions[false].Any())
            {
                return (document, shown);
            }

            shown = ShowUnused(shown, [.. definitions[true]], [.. definitions[false]]);
        }

        return (PlainText(body), body);
    }

    /// <returns><see langword="null"/> when the text is nested more deeply than Markdig allows.</returns>
    private static MarkdownDocument? ParseWithinNestingLimit(string text)
    {
        try
        {
            return Markdown.Parse(text, Pipeline);
        }
        catch (ArgumentException exception) when (exception is not ArgumentNullException)
        {
            // Markdig has no exception of its own for its nesting limit.
            return null;
        }
    }

    /// <summary>
    /// Escapes the unused definitions, which makes them paragraphs. A definition cannot follow a paragraph's line, so the
    /// used ones move to the top, where nothing in the body can come before them.
    /// </summary>
    private static string ShowUnused(string body, LinkReferenceDefinition[] used, LinkReferenceDefinition[] unused)
    {
        var shown = new StringBuilder(body);
        foreach (var definition in used.Concat(unused).OrderByDescending(definition => definition.Span.Start))
        {
            if (used.Contains(definition))
            {
                shown.Remove(definition.Span.Start, definition.Span.Length);
            }
            else
            {
                shown.Insert(definition.Span.Start, '\\');
            }
        }

        foreach (var definition in used)
        {
            shown.Insert(0, $"[{Escape(definition.Label, "\\[]")}]: <{Escape(definition.Url, "\\<>")}>\n\n");
        }

        return shown.ToString();
    }

    private static string Escape(string? text, string special) =>
        string.Concat((text ?? "").Select(character => special.Contains(character) ? $"\\{character}" : $"{character}"));

    /// <summary>Markdig leaves an unclosed <c>[</c> or <c>![</c> as a parent of the text after it, not as text.</summary>
    private static MarkdownDocument KeepOpenBrackets(MarkdownDocument document)
    {
        foreach (var bracket in document.Descendants<LinkDelimiterInline>().ToArray())
        {
            bracket.ReplaceBy(new LiteralInline(bracket.ToLiteral()));
        }

        return document;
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
