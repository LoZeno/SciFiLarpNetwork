using System.Text;
using System.Text.RegularExpressions;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static partial class ContentBodyEdits
{
    /// <summary>
    /// Puts <paramref name="marker"/> on both sides of the selected words, <c>**</c> for bold or <c>*</c> for italic, or
    /// takes it away when all of them have it, also when the marked phrase is longer; with nothing but spaces selected the
    /// caret ends up between the two markers, ready for typing, and pressed again after the typed words it goes past the
    /// second one. Markdown reads no emphasis around outer spaces, across paragraphs or around a list marker, so each line
    /// is marked by itself and those stay outside. Pictures, dividers and code blocks stay as they are.
    /// </summary>
    public static ContentBodyEdit Wrap(string text, int selectionStart, int selectionEnd, string marker)
    {
        var (start, end) = Order(text, selectionStart, selectionEnd);
        (int Start, int End)[] selected = [.. SelectedWords(text, start, end)];
        if (selected.Length == 0)
        {
            if (!string.IsNullOrWhiteSpace(text[start..end]))
            {
                return new ContentBodyEdit(text, start, end);
            }

            selected = [(end, end)];
        }

        if (start == end && EndEmphasis(text, end, marker) is { } ended)
        {
            return ended;
        }

        (int Start, int End, int Asterisks)[] words = [.. selected.Select(range => WithEmphasis(text, range.Start, range.End))];
        var removes = words.All(IsMarked);
        var changed = new StringBuilder();
        var copied = 0;
        int? newStart = null;
        var newEnd = 0;
        foreach (var range in words)
        {
            var added = IsMarked(range) ? string.Empty : marker;
            var edges = removes
                ? EdgesWithout(text, range.Start, range.End, marker)
                : (range.Start, Open: added, Close: added, range.End);
            changed.Append(text[copied..edges.Start]).Append(edges.Open);
            newStart ??= changed.Length;
            changed.Append(text[range.Start..range.End]);
            newEnd = changed.Length;
            changed.Append(edges.Close);
            copied = edges.End;
        }

        return new ContentBodyEdit(changed.Append(text[copied..]).ToString(), newStart ?? start, newEnd);

        bool IsMarked((int Start, int End, int Asterisks) range) =>
            HasMarker(range.Asterisks, marker) || IsInsideEmphasis(text, range.Start, range.End, marker);
    }

    /// <summary>
    /// Takes the marker away beside the words, or ends the longer phrase before them and starts it again after them: the
    /// new text <c>Open</c> goes from <c>Start</c> up to the words, and <c>Close</c> from the words up to <c>End</c>.
    /// </summary>
    private static (int Start, string Open, string Close, int End) EdgesWithout(string text, int start, int end, string marker)
    {
        var before = text[..start].TrimEnd();
        var after = text[end..].TrimStart();
        var afterStart = text.Length - after.Length;
        var startsPhrase = HasMarker(AsterisksAtEnd(before), marker);
        var endsPhrase = HasMarker(AsterisksAtStart(after), marker);
        return (
            before.Length - (startsPhrase ? marker.Length : 0),
            (startsPhrase ? string.Empty : marker) + text[before.Length..start],
            text[end..afterStart] + (endsPhrase ? string.Empty : marker),
            afterStart + (endsPhrase ? marker.Length : 0));
    }

    /// <summary>Whether the words are part of a longer phrase with this marker, which starts and ends on their line.</summary>
    private static bool IsInsideEmphasis(string text, int start, int end, string marker)
    {
        var lineStart = LineStart(text, start);
        var lineEnd = text.IndexOf('\n', end) is var next && next >= 0 ? next : text.Length;
        var wordsStart = lineStart + LineMarkers().Match(text[lineStart..lineEnd]).Length;
        (int Start, int End)[] runs =
        [
            .. UnescapedAsteriskRuns().Matches(text[wordsStart..lineEnd])
                .Where(run => HasMarker(run.Length, marker))
                .Select(run => (wordsStart + run.Index, wordsStart + run.Index + run.Length)),
        ];
        (int Start, int End)[] before = [.. runs.Where(run => run.End <= start)];
        (int Start, int End)[] after = [.. runs.Where(run => run.Start >= end)];
        return start < end
            && before.Length % 2 == 1
            && after.Length % 2 == 1
            && before.Length + after.Length == runs.Length
            && !char.IsWhiteSpace(text[before[^1].End])
            && !char.IsWhiteSpace(text[after[0].Start - 1]);
    }

    /// <summary>Takes a caret at the end of emphasised words past their closing marker, with the spaces typed after them.</summary>
    private static ContentBodyEdit? EndEmphasis(string text, int caret, string marker)
    {
        var line = text[LineStart(text, caret)..caret];
        var typed = line[LineMarkers().Match(line).Length..];
        var words = typed.TrimEnd();
        var isOpen = AsteriskRuns().Matches(words).Count(run => HasMarker(run.Length, marker)) % 2 == 1;
        var isEmpty = HasMarker(AsterisksAtEnd(words), marker);
        if (!isOpen || isEmpty || !HasMarker(AsterisksAtStart(text[caret..]), marker))
        {
            return null;
        }

        var spaces = typed[words.Length..];
        var before = text[..(caret - spaces.Length)] + marker + spaces;
        return new ContentBodyEdit(before + text[(caret + marker.Length)..], before.Length, before.Length);
    }

    /// <summary>One asterisk on each side is italic, two are bold, three are both.</summary>
    private static bool HasMarker(int asterisks, string marker) => marker == "*" ? asterisks % 2 == 1 : asterisks >= 2;

    /// <summary>
    /// The words without the asterisks around them, which may be inside the selection, outside it, or on both sides, and
    /// how many there are on each side.
    /// </summary>
    private static (int Start, int End, int Asterisks) WithEmphasis(string text, int start, int end)
    {
        var selected = text[start..end];
        var coreStart = start + AsterisksAtStart(selected);
        var coreEnd = end - AsterisksAtEnd(selected);
        if (coreStart < coreEnd && IsOnePair(text[coreStart..coreEnd]))
        {
            return (coreStart, coreEnd, AsterisksAround(text, coreStart, coreEnd));
        }

        var outside = AsterisksAround(text, start, end);
        var cutsTwoPairs = outside > 0 && start < end && coreStart == start && coreEnd == end;
        return cutsTwoPairs ? WithEmphasis(text, start - outside, end + outside) : (start, end, outside);
    }

    /// <summary>
    /// Whether the asterisks around the text belong together, unlike those of <c>**one** and **two**</c>: the first ones
    /// inside it start another phrase, or stand alone between two letters or digits.
    /// </summary>
    private static bool IsOnePair(string core)
    {
        if (AsteriskRuns().Matches(core).ToArray() is not [var first, .. var others])
        {
            return true;
        }

        var before = core[first.Index - 1];
        var isBeforeWord = char.IsLetterOrDigit(core[first.Index + first.Length]);
        return char.IsWhiteSpace(before) || (isBeforeWord && (!char.IsLetterOrDigit(before) || others.Length % 2 == 0));
    }

    private static int AsterisksAround(string text, int start, int end) =>
        Math.Min(AsterisksAtEnd(text[..start]), AsterisksAtStart(text[end..]));

    private static int AsterisksAtStart(string text) => text.Length - text.TrimStart('*').Length;

    private static int AsterisksAtEnd(string text) => text.Length - text.TrimEnd('*').Length;

    /// <summary>
    /// Starts every line the selection touches with the prefix for its position, counting from 1, such as <c>- </c>
    /// for a bulleted list or <c>1. </c> for a numbered one, in place of the list or heading markers it has; when all of
    /// them have this kind of marker, takes it away. Blank lines between selected ones, dividers and code blocks stay as
    /// they are. Selected lines stay selected; a caret stays where it was in its line, so typing goes on.
    /// </summary>
    public static ContentBodyEdit PrefixLines(string text, int selectionStart, int selectionEnd, Func<int, string> prefix)
    {
        var (start, end) = Order(text, selectionStart, selectionEnd);
        var firstLine = LineStart(text, start);
        var endsAfterLine = end > start && text[end - 1] == '\n';
        var lastLineEnd = text.IndexOf('\n', endsAfterLine ? end - 1 : end) is var after && after >= 0 ? after : text.Length;
        var isOneLine = !text[firstLine..lastLineEnd].Contains('\n');
        (int Start, int Indent, string Markers)[] lines =
        [
            .. WordLines(text)
                .Where(line => line.End >= firstLine && line.End <= lastLineEnd)
                .Select(line => (Start: LineStart(text, line.End), line.End))
                .Where(line => isOneLine || !string.IsNullOrWhiteSpace(text[line.Start..line.End]))
                .Select(line => WithMarkers(text, line.Start, line.End)),
        ];
        if (lines.Length == 0)
        {
            return new ContentBodyEdit(text, start, end);
        }

        var kind = MarkerKind(prefix(1));
        var removes = lines.All(line => MarkerKind(line.Markers) == kind);
        var changed = new StringBuilder();
        var copied = 0;
        foreach (var (index, line) in lines.Index())
        {
            var isSameKind = MarkerKind(line.Markers) == kind;
            var markersStart = line.Markers.Length == 0 ? line.Start : line.Start + line.Indent;
            changed.Append(text[copied..markersStart]).Append(removes ? string.Empty : prefix(index + 1));
            copied = markersStart + (isSameKind ? FirstMarker(line.Markers).Length : line.Markers.Length);
        }

        changed.Append(text[copied..]);
        var grown = changed.Length - text.Length;
        var caret = Math.Max(firstLine, start + grown);
        return start == end
            ? new ContentBodyEdit(changed.ToString(), caret, caret)
            : new ContentBodyEdit(changed.ToString(), firstLine, lastLineEnd + grown);
    }

    private static int LineStart(string text, int position) => position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;

    private static (int Start, int Indent, string Markers) WithMarkers(string text, int start, int end)
    {
        var match = ListMarkers().Match(text[start..end]);
        return (start, match.Groups["indent"].Length, match.Groups["markers"].Value);
    }

    private static string FirstMarker(string markers) => markers[..(markers.IndexOf(' ') + 1)];

    /// <summary>
    /// The same text for every bullet and for every number, so <c>* </c> counts as the <c>- </c> of the bulleted list button.
    /// </summary>
    private static string MarkerKind(string markers) => FirstMarker(markers) switch
    {
        ['*' or '+', ..] => "- ",
        [>= '0' and <= '9', ..] => "1. ",
        var marker => marker,
    };

    /// <summary>Replaces the selection with <paramref name="block"/> as a paragraph of its own, and puts the caret after it.</summary>
    public static ContentBodyEdit InsertBlock(string text, int selectionStart, int selectionEnd, string block)
    {
        var (start, end) = Order(text, selectionStart, selectionEnd);
        var before = text[..start].TrimEnd(' ', '\t');
        var after = text[end..].TrimStart(' ', '\t');
        var lead = before.Length == 0 ? string.Empty : before.EndsWith("\n\n", StringComparison.Ordinal) ? string.Empty : before.EndsWith('\n') ? "\n" : "\n\n";
        var trail = after.Length == 0 ? string.Empty : after.StartsWith("\n\n", StringComparison.Ordinal) ? string.Empty : after.StartsWith('\n') ? "\n" : "\n\n";
        var inserted = before + lead + block + trail;
        return new ContentBodyEdit(inserted + after, inserted.Length, inserted.Length);
    }

    /// <summary>The selected words of every line that can be emphasised, without the spaces around them.</summary>
    private static IEnumerable<(int Start, int End)> SelectedWords(string text, int start, int end)
    {
        foreach (var line in WordLines(text).Where(line => !OnlyPicture().IsMatch(text[line.Start..line.End].Trim())))
        {
            var from = Math.Max(start, line.Start);
            var selected = text[from..Math.Max(from, Math.Min(end, line.End))];
            var words = selected.Trim();
            if (words.Length > 0)
            {
                var wordsStart = from + selected.Length - selected.TrimStart().Length;
                yield return (wordsStart, wordsStart + words.Length);
            }
        }
    }

    /// <summary>The lines without their markers, leaving out dividers and code blocks.</summary>
    private static IEnumerable<(int Start, int End)> WordLines(string text)
    {
        var openFence = string.Empty;
        var lineStart = 0;
        foreach (var line in text.Split('\n'))
        {
            var markers = LineMarkers().Match(line).Length;
            var fence = CodeFence().Match(line[markers..].Trim()).Value;
            if (openFence.Length > 0)
            {
                openFence = fence == openFence ? string.Empty : openFence;
            }
            else if (fence.Length > 0)
            {
                openFence = fence;
            }
            else if (!Divider().IsMatch(line.Trim()))
            {
                yield return (lineStart + markers, lineStart + line.Length);
            }

            lineStart += line.Length + 1;
        }
    }

    /// <summary>The list, quote and heading markers at the start of a line.</summary>
    [GeneratedRegex(@"^\s*(?:(?:[-*+>]|#{1,6}|[0-9]{1,9}[.)]) )*")]
    private static partial Regex LineMarkers();

    /// <summary>The spaces before a line's list and heading markers, and those markers; a number after another marker is text.</summary>
    [GeneratedRegex(@"^(?<indent>\s*)(?<markers>(?:(?:[-*+]|#{1,6}|[0-9]{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)")]
    private static partial Regex ListMarkers();

    [GeneratedRegex(@"\*+")]
    private static partial Regex AsteriskRuns();

    /// <summary>The asterisks that stand together, without those written as text with a backslash.</summary>
    [GeneratedRegex(@"(?<![\\*])\*+")]
    private static partial Regex UnescapedAsteriskRuns();

    [GeneratedRegex("^(?:[-*_=] *){3,}$")]
    private static partial Regex Divider();

    [GeneratedRegex(@"^!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])$")]
    private static partial Regex OnlyPicture();

    [GeneratedRegex("^(?:`{3}(?=`*[^`]*$)|~{3})")]
    private static partial Regex CodeFence();

    private static (int Start, int End) Order(string text, int selectionStart, int selectionEnd)
    {
        var start = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        return (start, end);
    }
}
