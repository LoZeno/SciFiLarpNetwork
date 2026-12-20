using System.Globalization;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>
/// Turns a content body into the blocks every client draws, parsed with the same Markdown dialect the backend checks.
/// Raw HTML stays text and links stay text.
/// </summary>
/// <param name="findKind">What a library entry is, or <see langword="null"/> when it is not in the library.</param>
public sealed class ContentBlockBuilder(Func<Guid, ContentMediaKind?> findKind)
{
    public IReadOnlyList<ContentBlock> Build(string body) => Build(ContentMarkdown.Parse(body));

    /// <param name="document">A body parsed with <see cref="ContentMarkdown.Parse"/>.</param>
    public IReadOnlyList<ContentBlock> Build(MarkdownDocument document)
    {
        var blocks = new List<ContentBlock>();
        AddBlocks(blocks, document, indent: 0);
        return blocks;
    }

    private void AddBlocks(List<ContentBlock> blocks, ContainerBlock container, int indent)
    {
        foreach (var block in container)
        {
            AddBlock(blocks, block, indent, marker: string.Empty);
        }
    }

    private void AddBlock(List<ContentBlock> blocks, Block block, int indent, string marker)
    {
        switch (block)
        {
            case HeadingBlock heading:
                AddInlines(blocks, heading.Inline, heading.Level, marker, indent);
                break;
            case ParagraphBlock paragraph:
                AddInlines(blocks, paragraph.Inline, 0, marker, indent);
                break;
            case ListBlock list:
                AddList(blocks, list, indent);
                break;
            case QuoteBlock quote:
                AddBlocks(blocks, quote, indent + 1);
                break;
            case CodeBlock code:
                blocks.Add(new ContentTextBlock([new ContentInline(CodeText(code), IsCode: true)], 0, marker, indent));
                break;
            case ThematicBreakBlock:
                blocks.Add(new ContentRuleBlock(indent));
                break;
            case ContainerBlock other:
                AddBlocks(blocks, other, indent);
                break;
        }
    }

    private void AddList(List<ContentBlock> blocks, ListBlock list, int indent)
    {
        var number = int.TryParse(list.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var listStart) ? listStart : 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var marker = list.IsOrdered ? $"{number++}." : "•";
            var start = blocks.Count;
            var first = true;
            foreach (var child in item)
            {
                AddBlock(blocks, child, indent + 1, first ? marker : string.Empty);
                first = false;
            }

            if (!blocks.Skip(start).OfType<ContentTextBlock>().Any(text => text.Indent == indent + 1 && text.HasMarker))
            {
                blocks.Insert(start, new ContentTextBlock([], 0, marker, indent + 1));
            }
        }
    }

    /// <summary>Markdown reads the words after an opening fence as the name of a language, but they may be the author's text.</summary>
    private static string CodeText(CodeBlock code)
    {
        var lines = code.Lines.ToString();
        var opening = code is FencedCodeBlock fenced ? $"{fenced.Info} {fenced.Arguments}".Trim() : string.Empty;
        return opening.Length == 0 ? lines : lines.Length == 0 ? opening : $"{opening}\n{lines}";
    }

    /// <summary>Adds the text of a paragraph or heading, with each picture or video as a block of its own.</summary>
    private void AddInlines(List<ContentBlock> blocks, ContainerInline? container, int headingLevel, string marker,
        int indent)
    {
        var runs = new List<ContentInline>();
        void Flush()
        {
            if (runs.Count > 0 && runs.Any(run => !string.IsNullOrWhiteSpace(run.Text)))
            {
                blocks.Add(new ContentTextBlock([.. runs], headingLevel, marker, indent));
                marker = string.Empty;
            }

            runs.Clear();
        }

        void AddMedia(LinkInline image)
        {
            Flush();
            blocks.Add(MediaBlock(image, indent));
        }

        foreach (var inline in container ?? [])
        {
            AddRuns(runs, inline, AddMedia, isBold: false, isItalic: false);
        }

        Flush();
    }

    private static void AddRuns(List<ContentInline> runs, Inline inline, Action<LinkInline> addMedia, bool isBold,
        bool isItalic)
    {
        switch (inline)
        {
            case LinkInline { IsImage: true } image:
                addMedia(image);
                break;
            case LiteralInline literal:
                runs.Add(new ContentInline(literal.Content.ToString(), isBold, isItalic));
                break;
            case CodeInline code:
                runs.Add(new ContentInline(code.Content, isBold, isItalic, IsCode: true));
                break;
            case LineBreakInline lineBreak:
                runs.Add(new ContentInline(lineBreak.IsHard ? "\n" : " ", isBold, isItalic, IsLineBreak: true));
                break;
            case HtmlEntityInline entity:
                runs.Add(new ContentInline(entity.Transcoded.ToString(), isBold, isItalic));
                break;
            case AutolinkInline autolink:
                runs.Add(new ContentInline(autolink.Url, isBold, isItalic));
                break;
            case EmphasisInline emphasis:
                foreach (var child in emphasis)
                {
                    AddRuns(runs, child, addMedia, isBold || emphasis.DelimiterCount >= 2,
                        isItalic || emphasis.DelimiterCount % 2 == 1);
                }

                break;
            case ContainerInline other:
                foreach (var child in other)
                {
                    AddRuns(runs, child, addMedia, isBold, isItalic);
                }

                break;
        }
    }

    private ContentBlock MediaBlock(LinkInline image, int indent)
    {
        if (ContentBodyMedia.Read(image) is not { } embed)
        {
            return new ContentProblemBlock(ContentBlockProblem.ExternalImage, indent);
        }

        if (findKind(embed.MediaId) is not { } kind)
        {
            return new ContentProblemBlock(ContentBlockProblem.UnknownMedia, indent);
        }

        var options = kind == ContentMediaKind.Video ? embed.Options : ContentVideoOptions.None;
        return new ContentMediaBlock(embed.MediaId, kind, embed.Text, options, indent);
    }
}
