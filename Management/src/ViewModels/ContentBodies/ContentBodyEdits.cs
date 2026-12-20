using System.Text;
using System.Text.RegularExpressions;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static partial class ContentBodyEdits
{
    /// <summary>
    /// Puts <paramref name="marker"/> on both sides of the selected words, <c>**</c> for bold or <c>*</c> for italic, or
    /// takes it away when all of them have it, also when the marked phrase is longer; words beside a marked phrase join it.
    /// With nothing but spaces selected the caret ends up between the two markers, ready for typing, and pressed again
    /// after the typed words it goes past the second one. Markdown reads no emphasis around outer spaces, across paragraphs
    /// or around a list marker, so each line is marked by itself and those stay outside. Pictures, dividers and code blocks
    /// stay as they are.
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
        (int Start, string Open, string Close, int End)?[] unmarked = [.. words.Select(range => EdgesWithout(text, range, marker))];
        var removes = unmarked.All(edges => edges is not null);
        var changed = new StringBuilder();
        var copied = 0;
        int? newStart = null;
        var newEnd = 0;
        foreach (var (index, range) in words.Index())
        {
            var edges = unmarked[index] is not { } without ? EdgesWith(text, range, marker)
                : removes ? without
                : (range.Start, Open: string.Empty, Close: string.Empty, range.End);
            changed.Append(text[copied..edges.Start]).Append(edges.Open);
            newStart ??= changed.Length;
            changed.Append(text[range.Start..range.End]);
            newEnd = changed.Length;
            changed.Append(edges.Close);
            copied = edges.End;
        }

        return new ContentBodyEdit(changed.Append(text[copied..]).ToString(), newStart ?? start, newEnd);
    }

    /// <summary>
    /// Takes the marker away beside the words, or ends the longer phrase before them and starts it again after them, with
    /// spaces and punctuation outside both parts; null when the words have no such marker. The new text <c>Open</c> goes
    /// from <c>Start</c> up to the words, and <c>Close</c> from the words up to <c>End</c>.
    /// </summary>
    private static (int Start, string Open, string Close, int End)? EdgesWithout(
        string text, (int Start, int End, int Asterisks) range, string marker)
    {
        if (HasMarker(range.Asterisks, marker))
        {
            return (range.Start - marker.Length, string.Empty, string.Empty, range.End + marker.Length);
        }

        var (before, after, outerStart, outerEnd, isCrossed) = MarkersAround(text, range, marker);
        if (isCrossed
            || before.Length % 2 == 0
            || after.Length % 2 == 0
            || char.IsWhiteSpace(text[before[^1].End])
            || char.IsWhiteSpace(text[after[0].Start - 1]))
        {
            return null;
        }

        var first = text[before[^1].End..outerStart];
        var second = text[outerEnd..after[0].Start];
        var opens = UnescapedAsteriskRuns().Matches(first);
        var closes = UnescapedAsteriskRuns().Matches(second);
        var isNested = opens.Count % 2 == 1 && closes.Count % 2 == 1;
        var (beforeInner, innerOpen, inBefore) = SplitAround(first, isNested ? opens[^1] : null);
        var (inAfter, innerClose, afterInner) = SplitAround(second, isNested ? closes[0] : null);
        return (
            before[^1].End - marker.Length,
            MarkedUpToWords(beforeInner, marker) + innerOpen + MarkedUpToWords(inBefore, marker) + text[outerStart..range.Start],
            text[range.End..outerEnd] + MarkedFromWords(inAfter, marker) + innerClose + MarkedFromWords(afterInner, marker),
            after[0].Start + marker.Length);
    }

    /// <summary>The text before the asterisks of other emphasis that goes on around the selected words, those, and the text after.</summary>
    private static (string Before, string Asterisks, string After) SplitAround(string text, Match? run) =>
        run is null
            ? (text, string.Empty, string.Empty)
            : (text[..run.Index], run.Value, text[(run.Index + run.Length)..]);

    private static string MarkedUpToWords(string text, string marker) =>
        PartsOf(text) is [.., var last] ? marker + text[..last.End] + marker + text[last.End..] : text;

    private static string MarkedFromWords(string text, string marker) =>
        PartsOf(text) is [var first, ..] ? text[..first.Start] + marker + text[first.Start..] + marker : text;

    /// <summary>Puts the marker beside the words, or moves the one of a phrase next to them so that they become part of it.</summary>
    private static (int Start, string Open, string Close, int End) EdgesWith(
        string text, (int Start, int End, int Asterisks) range, string marker)
    {
        var (before, after, outerStart, outerEnd, isCrossed) = MarkersAround(text, range, marker);
        var joinsBefore = !isCrossed
            && before is [.., var opened, var closed]
            && before.Length % 2 == 0
            && closed.End - closed.Start == opened.End - opened.Start
            && !char.IsWhiteSpace(text[closed.Start - 1])
            && PartsOf(text[closed.End..outerStart]).Length == 0;
        var joinsAfter = !isCrossed
            && after is [var opening, var closing, ..]
            && after.Length % 2 == 0
            && opening.End - opening.Start == closing.End - closing.Start
            && !char.IsWhiteSpace(text[opening.End])
            && PartsOf(text[outerEnd..opening.Start]).Length == 0;
        var (start, open) = joinsBefore
            ? (before[^1].End - marker.Length, text[before[^1].End..range.Start])
            : (range.Start, marker);
        var (end, close) = joinsAfter
            ? (after[0].Start + marker.Length, text[range.End..after[0].Start])
            : (range.End, marker);
        return (start, open, close, end);
    }

    /// <summary>
    /// The asterisks with this marker on the line of some words, before and after them, and whether there are also some
    /// inside; <c>OuterStart</c> and <c>OuterEnd</c> hold the words with the asterisks of the other kind of emphasis.
    /// </summary>
    private static ((int Start, int End)[] Before, (int Start, int End)[] After, int OuterStart, int OuterEnd, bool IsCrossed) MarkersAround(
        string text, (int Start, int End, int Asterisks) range, string marker)
    {
        var outerStart = range.Start - range.Asterisks;
        var outerEnd = range.End + range.Asterisks;
        var lineStart = LineStart(text, range.Start);
        var lineEnd = text.IndexOf('\n', range.End) is var next && next >= 0 ? next : text.Length;
        var wordsStart = lineStart + LineMarkers().Match(text[lineStart..lineEnd]).Length;
        (int Start, int End)[] runs =
        [
            .. UnescapedAsteriskRuns().Matches(text[wordsStart..lineEnd])
                .Select(run => (wordsStart + run.Index, wordsStart + run.Index + run.Length)),
        ];
        return (
            [.. runs.Where(run => run.Start < outerStart).Select(run => (run.Start, Math.Min(run.End, outerStart))).Where(IsMarker)],
            [.. runs.Where(run => run.End > outerEnd).Select(run => (Math.Max(run.Start, outerEnd), run.End)).Where(IsMarker)],
            outerStart,
            outerEnd,
            runs.Any(run => run.End > range.Start && run.Start < range.End && IsMarker(run)));

        bool IsMarker((int Start, int End) run) => HasMarker(run.End - run.Start, marker);
    }

    private static (int Start, int End)[] PartsOf(string text) =>
    [
        .. PhraseParts().Matches(text)
            .Where(part => !part.Value.StartsWith('\\'))
            .Select(part => (part.Index, part.Index + part.Length)),
    ];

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

    /// <summary>
    /// What a phrase can start or end with: letters, digits, pictures, code and other markers, or text after a backslash.
    /// </summary>
    [GeneratedRegex(@"\\[^\p{L}\p{N}]|!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])|[\p{L}\p{N}*`]")]
    private static partial Regex PhraseParts();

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
