using System.Text;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <summary>Finds and writes the pictures and videos of a content body.</summary>
public static class ContentBodyMedia
{
    public const string Scheme = "media:";

    private static readonly Dictionary<string, ContentVideoOptions> OptionNames = new(StringComparer.Ordinal)
    {
        ["autoplay"] = ContentVideoOptions.Autoplay,
        ["loop"] = ContentVideoOptions.Loop,
        ["controls"] = ContentVideoOptions.Controls
    };

    /// <summary>Every image of the body in document order, or the first problem found.</summary>
    public static ContentBodyMediaScan Scan(string body)
    {
        var embeds = new List<ContentMediaEmbed>();
        foreach (var image in Images(ContentMarkdown.Parse(body)))
        {
            if (Read(image) is not { } embed)
            {
                return ContentBodyMediaScan.Failed(Problem(image));
            }

            if (string.IsNullOrWhiteSpace(embed.Text))
            {
                return ContentBodyMediaScan.Failed(ContentBodyMediaProblem.MissingText);
            }

            embeds.Add(embed);
        }

        return new ContentBodyMediaScan(embeds, null);
    }

    /// <summary>
    /// Checks the rules of a body's pictures and videos that need no stored data, shared by every feature that places
    /// media: each image names library media with text, and there are at most <paramref name="maximumMedia"/>.
    /// </summary>
    public static ContentBodyCheck Check(string body, int maximumMedia)
    {
        var scan = Scan(body);
        ContentBodyProblem? problem = scan.Problem switch
        {
            ContentBodyMediaProblem.ExternalImage => ContentBodyProblem.ExternalImage,
            ContentBodyMediaProblem.MissingText => ContentBodyProblem.MissingMediaText,
            ContentBodyMediaProblem.InvalidReference => ContentBodyProblem.InvalidMediaReference,
            _ => scan.Embeds.Count > maximumMedia ? ContentBodyProblem.TooManyMedia : null
        };
        return problem is null ? new ContentBodyCheck(scan.Embeds, null) : new ContentBodyCheck([], problem);
    }

    /// <summary>Whether the body places any picture or video, from the library or not.</summary>
    public static bool HasImages(string body) => Images(ContentMarkdown.Parse(body)).Any();

    /// <summary>The distinct library media a parsed body names, whether or not the library still has them.</summary>
    public static Guid[] MediaIds(MarkdownDocument document) =>
        [.. Images(document).Select(Read).OfType<ContentMediaEmbed>().Select(embed => embed.MediaId).Distinct()];

    /// <summary>The images of a parsed body, in document order.</summary>
    public static IEnumerable<LinkInline> Images(MarkdownDocument document) =>
        document.Descendants<LinkInline>().Where(link => link.IsImage);

    /// <summary>The library media an image names, or <see langword="null"/> when it names anything else.</summary>
    public static ContentMediaEmbed? Read(LinkInline image)
    {
        if (MediaId(image) is not { } mediaId)
        {
            return null;
        }

        var address = image.Url![Scheme.Length..];
        var query = address.IndexOf('?', StringComparison.Ordinal);
        var options = query < 0 ? ContentVideoOptions.None : ReadOptions(address[(query + 1)..]);
        return options is { } valid ? new ContentMediaEmbed(mediaId, Text(image).Trim(), valid) : null;
    }

    /// <summary>
    /// The library media an image names, even when its text or video options are broken, or <see langword="null"/>
    /// when it names anything else.
    /// </summary>
    public static Guid? MediaId(LinkInline image)
    {
        if (image.Url is not { } url || !url.StartsWith(Scheme, StringComparison.Ordinal))
        {
            return null;
        }

        var address = url[Scheme.Length..];
        var query = address.IndexOf('?', StringComparison.Ordinal);
        var id = query < 0 ? address : address[..query];
        return Guid.TryParseExact(id, "D", out var mediaId) && mediaId != Guid.Empty ? mediaId : null;
    }

    /// <summary>The Markdown that places a library picture or video, for editors to insert.</summary>
    public static string Write(ContentMediaEmbed embed)
    {
        var options = OptionNames.Where(option => embed.Options.HasFlag(option.Value)).Select(option => option.Key).ToArray();
        var address = options.Length == 0
            ? $"{Scheme}{embed.MediaId:D}"
            : $"{Scheme}{embed.MediaId:D}?{string.Join('&', options)}";
        return $"![{EscapeText(embed.Text)}]({address})";
    }

    /// <summary>Puts its describing text in the place of each picture or video that <paramref name="isReplaced"/> picks.</summary>
    public static string ReplaceWithText(string body, Func<Guid, bool> isReplaced)
    {
        var (document, source) = ContentMarkdown.ParseWithSource(body);
        var replaced = Images(document).Where(image => MediaId(image) is { } mediaId && isReplaced(mediaId)).ToHashSet();
        if (replaced.Count == 0)
        {
            return body;
        }

        var text = new StringBuilder(source);
        foreach (var image in replaced.Where(image => !IsInside(image, replaced)).OrderByDescending(image => image.Span.Start))
        {
            text.Remove(image.Span.Start, image.Span.Length);
            text.Insert(image.Span.Start, EscapeBlockStart(EscapeText(Text(image).Trim())));
        }

        return text.ToString();
    }

    /// <summary>Whether the image is part of the describing text of another one that is replaced.</summary>
    private static bool IsInside(LinkInline image, HashSet<LinkInline> replaced)
    {
        for (var parent = image.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is LinkInline link && replaced.Contains(link))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Keeps text that comes first on a line from becoming a heading, a list or a quote.</summary>
    private static string EscapeBlockStart(string text)
    {
        var digits = text.TakeWhile(char.IsAsciiDigit).Count();
        return digits < text.Length && (digits > 0 ? text[digits] is '.' or ')' : text[0] is '#' or '>' or '-' or '+' or '~' or '=')
            ? text.Insert(digits, "\\")
            : text;
    }

    private static ContentBodyMediaProblem Problem(LinkInline image) =>
        image.Url is { } url && url.StartsWith(Scheme, StringComparison.Ordinal)
            ? ContentBodyMediaProblem.InvalidReference
            : ContentBodyMediaProblem.ExternalImage;

    private static ContentVideoOptions? ReadOptions(string query)
    {
        var options = ContentVideoOptions.None;
        foreach (var name in query.Split('&'))
        {
            if (!OptionNames.TryGetValue(name, out var option) || options.HasFlag(option))
            {
                return null;
            }

            options |= option;
        }

        return options;
    }

    private static string Text(ContainerInline container)
    {
        var text = new StringBuilder();
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    text.Append(literal.Content);
                    break;
                case CodeInline code:
                    text.Append(code.Content);
                    break;
                case LineBreakInline:
                    text.Append(' ');
                    break;
                case ContainerInline child:
                    text.Append(Text(child));
                    break;
            }
        }

        return text.ToString();
    }

    private static string EscapeText(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var character in text.ReplaceLineEndings(" "))
        {
            if (character is '\\' or '[' or ']' or '*' or '_' or '`' or '!' or '<' or '&')
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }
}
