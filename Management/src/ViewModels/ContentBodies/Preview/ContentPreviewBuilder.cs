using SciFiLarpNetwork.Management.ViewModels.Media;
using System.Globalization;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;

/// <summary>
/// Turns a story body into the blocks the preview draws, parsed with the same Markdown dialect the backend checks.
/// Raw HTML stays text and links stay text, as players will see them.
/// </summary>
public sealed class ContentPreviewBuilder(Func<Guid, MediaItem?> findMedia, Func<string, string> translate)
{
    public IReadOnlyList<ContentPreviewBlock> Build(string body)
    {
        var blocks = new List<ContentPreviewBlock>();
        AddBlocks(blocks, ContentMarkdown.Parse(body), indent: 0);
        return blocks;
    }

    private void AddBlocks(List<ContentPreviewBlock> blocks, ContainerBlock container, int indent)
    {
        foreach (var block in container)
        {
            AddBlock(blocks, block, indent, marker: string.Empty);
        }
    }

    private void AddBlock(List<ContentPreviewBlock> blocks, Block block, int indent, string marker)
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
                blocks.Add(new ContentPreviewText([new ContentPreviewInline(code.Lines.ToString(), IsCode: true)], 0, marker, indent));
                break;
            case ThematicBreakBlock:
                blocks.Add(new ContentPreviewRule(indent));
                break;
            case ContainerBlock other:
                AddBlocks(blocks, other, indent);
                break;
        }
    }

    private void AddList(List<ContentPreviewBlock> blocks, ListBlock list, int indent)
    {
        var number = int.TryParse(list.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) ? start : 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var marker = list.IsOrdered ? $"{number++}." : "•";
            var first = true;
            foreach (var child in item)
            {
                AddBlock(blocks, child, indent + 1, first ? marker : string.Empty);
                first = false;
            }
        }
    }

    /// <summary>Adds the text of a paragraph or heading, with each picture or video as a block of its own.</summary>
    private void AddInlines(List<ContentPreviewBlock> blocks, ContainerInline? container, int headingLevel, string marker,
        int indent)
    {
        var runs = new List<ContentPreviewInline>();
        void Flush()
        {
            if (runs.Count > 0 && runs.Any(run => !string.IsNullOrWhiteSpace(run.Text)))
            {
                blocks.Add(new ContentPreviewText([.. runs], headingLevel, marker, indent));
                marker = string.Empty;
            }

            runs.Clear();
        }

        foreach (var inline in container ?? [])
        {
            if (inline is LinkInline { IsImage: true } image)
            {
                Flush();
                blocks.Add(MediaBlock(image, indent));
                continue;
            }

            AddRuns(runs, inline, isBold: false, isItalic: false);
        }

        Flush();
    }

    private static void AddRuns(List<ContentPreviewInline> runs, Inline inline, bool isBold, bool isItalic)
    {
        switch (inline)
        {
            case LiteralInline literal:
                runs.Add(new ContentPreviewInline(literal.Content.ToString(), isBold, isItalic));
                break;
            case CodeInline code:
                runs.Add(new ContentPreviewInline(code.Content, isBold, isItalic, IsCode: true));
                break;
            case LineBreakInline lineBreak:
                runs.Add(new ContentPreviewInline(lineBreak.IsHard ? "\n" : " ", isBold, isItalic));
                break;
            case HtmlEntityInline entity:
                runs.Add(new ContentPreviewInline(entity.Transcoded.ToString(), isBold, isItalic));
                break;
            case AutolinkInline autolink:
                runs.Add(new ContentPreviewInline(autolink.Url, isBold, isItalic));
                break;
            case EmphasisInline emphasis:
                foreach (var child in emphasis)
                {
                    AddRuns(runs, child, isBold || emphasis.DelimiterCount >= 2, isItalic || emphasis.DelimiterCount % 2 == 1);
                }

                break;
            case ContainerInline other:
                foreach (var child in other)
                {
                    AddRuns(runs, child, isBold, isItalic);
                }

                break;
        }
    }

    private ContentPreviewBlock MediaBlock(LinkInline image, int indent)
    {
        if (ContentBodyMedia.Read(image) is not { } embed)
        {
            return new ContentPreviewProblem(translate("errors.externalImage"), indent);
        }

        if (findMedia(embed.MediaId) is not { } media)
        {
            return new ContentPreviewProblem(translate("errors.unknownMedia"), indent);
        }

        return media.IsVideo
            ? new ContentPreviewVideo(media.MediaId, embed.Text, DescribeVideo(media, embed.Options), indent)
            : new ContentPreviewPicture(media.MediaId, embed.Text, media.PictureContent, indent);
    }

    private string DescribeVideo(MediaItem media, ContentVideoOptions options)
    {
        var settings = new List<string>();
        if (options.HasFlag(ContentVideoOptions.Autoplay))
        {
            settings.Add(translate("media.autoplay"));
        }

        if (options.HasFlag(ContentVideoOptions.Loop))
        {
            settings.Add(translate("media.loop"));
        }

        if (options.HasFlag(ContentVideoOptions.Controls))
        {
            settings.Add(translate("media.controls"));
        }

        string[] parts = [media.Name, media.MediaType, MediaSizes.Format(media.ByteCount), .. settings];
        return string.Join(" · ", parts);
    }
}
