using System.Text;
using System.Text.RegularExpressions;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static partial class ContentBodyEdits
{
    /// <summary>
    /// Puts <paramref name="marker"/> on both sides of the selected words, <c>**</c> for bold or <c>*</c> for italic, or
    /// takes it away when all of them have it, also when the marked phrase is longer; words beside a marked phrase join it,
    /// and marks of the same kind among the words go. With nothing but spaces selected the caret ends up between the two
    /// markers, ready for typing, and pressed again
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

        (int Start, int End, int Asterisks)[] words = [.. selected.Select(range => WithEmphasis(text, range.Start, range.End, marker))];
        (int Start, string Open, string Words, string Close, int End)?[] unmarked = [.. words.Select(range => EdgesWithout(text, range, marker))];
        var removes = unmarked.All(edges => edges is not null);
        var changed = new StringBuilder();
        var copied = 0;
        int? newStart = null;
        var newEnd = 0;
        foreach (var (index, range) in words.Index())
        {
            var edges = unmarked[index] is not { } without ? EdgesWith(text, range, marker)
                : removes ? without
                : (range.Start, Open: string.Empty, Words: text[range.Start..range.End], Close: string.Empty, range.End);
            changed.Append(text[copied..edges.Start]).Append(edges.Open);
            newStart ??= changed.Length;
            changed.Append(edges.Words);
            newEnd = changed.Length;
            changed.Append(edges.Close);
            copied = edges.End;
        }

        return new ContentBodyEdit(changed.Append(text[copied..]).ToString(), newStart ?? start, newEnd);
    }

    /// <summary>
    /// Takes the marker away beside the words, or ends the longer phrase before them and starts it again after them, with
    /// spaces and punctuation outside both parts; null when the words have no such marker. The new text goes from
    /// <c>Start</c> to <c>End</c>: <c>Open</c>, the <c>Words</c> and <c>Close</c>.
    /// </summary>
    private static (int Start, string Open, string Words, string Close, int End)? EdgesWithout(
        string text, (int Start, int End, int Asterisks) range, string marker)
    {
        if (HasMarker(range.Asterisks, marker))
        {
            return (range.Start - marker.Length, string.Empty, text[range.Start..range.End], string.Empty, range.End + marker.Length);
        }

        var (before, inside, after, words, outer) = MarkersAround(text, range, marker);
        if (!IsWhollyMarked(text, words.Start, words.End, before.Length % 2 == 1, inside))
        {
            return null;
        }

        var startsInPhrase = before.Length % 2 == 1;
        var endsInPhrase = after.Length % 2 == 1;
        var first = startsInPhrase ? text[before[^1].End..outer.Start] : string.Empty;
        var second = endsInPhrase ? text[outer.End..after[0].Start] : string.Empty;
        var opens = UnescapedAsteriskRuns().Matches(first);
        var closes = UnescapedAsteriskRuns().Matches(second);
        var isNested = opens.Count % 2 == 1 && closes.Count % 2 == 1;
        var (beforeInner, innerOpen, inBefore) = SplitAround(first, isNested ? opens[^1] : null);
        var (inAfter, innerClose, afterInner) = SplitAround(second, isNested ? closes[0] : null);
        return (
            startsInPhrase ? before[^1].End - marker.Length : outer.Start,
            MarkedUpToWords(beforeInner, marker) + innerOpen + MarkedUpToWords(inBefore, marker) + text[outer.Start..words.Start],
            WithoutMarkers(text, words.Start, words.End, inside, marker),
            text[words.End..outer.End] + MarkedFromWords(inAfter, marker) + innerClose + MarkedFromWords(afterInner, marker),
            endsInPhrase ? after[0].Start + marker.Length : outer.End);
    }

    /// <summary>Whether phrases with this marker hold every letter, digit, picture and code of the words; a caret must be in one.</summary>
    private static bool IsWhollyMarked(string text, int start, int end, bool startsInPhrase, (int Start, int End)[] inside)
    {
        if (inside.Length == 0)
        {
            return startsInPhrase;
        }

        var isMarked = startsInPhrase;
        foreach (var run in inside.Append((Start: end, End: end)))
        {
            var between = text[start..run.Start];
            if (!isMarked && PartsOf(between).Any(part => between[part.Start] != '*'))
            {
                return false;
            }

            isMarked = !isMarked;
            start = run.End;
        }

        return true;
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

    /// <summary>
    /// Puts the marker beside the words, or moves the one of a phrase next to them so that they become part of it. Marks of
    /// the same kind among the words go, so that a later press finds only one pair around each phrase.
    /// </summary>
    private static (int Start, string Open, string Words, string Close, int End) EdgesWith(
        string text, (int Start, int End, int Asterisks) range, string marker)
    {
        var (before, inside, after, (start, end), outer) = MarkersAround(text, range, marker);
        var startsInPhrase = before.Length % 2 == 1;
        var endsInPhrase = after.Length % 2 == 1;
        var joinsBefore = !startsInPhrase
            && before is [.., var opened, var closed]
            && closed.End - closed.Start == opened.End - opened.Start
            && PartsOf(text[closed.End..outer.Start]).Length == 0;
        var joinsAfter = !endsInPhrase
            && after is [var opening, var closing, ..]
            && opening.End - opening.Start == closing.End - closing.Start
            && PartsOf(text[outer.End..opening.Start]).Length == 0;
        var (edgeStart, open) = joinsBefore
            ? (before[^1].End - marker.Length, text[before[^1].End..start])
            : (start, startsInPhrase ? string.Empty : marker);
        var (edgeEnd, close) = joinsAfter
            ? (after[0].Start + marker.Length, text[end..after[0].Start])
            : (end, endsInPhrase ? string.Empty : marker);
        return (edgeStart, open, WithoutMarkers(text, start, end, inside, marker), close, edgeEnd);
    }

    private static string WithoutMarkers(string text, int start, int end, (int Start, int End)[] runs, string marker)
    {
        var kept = new StringBuilder();
        var copied = start;
        foreach (var run in runs)
        {
            kept.Append(text[copied..(run.End - marker.Length)]);
            copied = run.End;
        }

        return kept.Append(text[copied..end]).ToString();
    }

    /// <summary>
    /// The asterisks that start and end phrases with this marker on the line of some words: before, inside and after them.
    /// <c>Words</c> holds the words with all of the asterisks that they start or end in, and <c>Outer</c> also those of the
    /// other kind of emphasis beside them.
    /// </summary>
    private static ((int Start, int End)[] Before, (int Start, int End)[] Inside, (int Start, int End)[] After, (int Start, int End) Words, (int Start, int End) Outer)
        MarkersAround(string text, (int Start, int End, int Asterisks) range, string marker)
    {
        (int Start, int End)[] runs =
        [
            .. PairsOnLine(text, range.Start, range.End, marker)
                .SelectMany(pair => ((int Start, int End)[])[pair.Opening, pair.Closing])
                .OrderBy(run => run.Start),
        ];
        (int Start, int End)[] inside = [.. runs.Where(IsInside)];
        (int Start, int End)[] outside = [.. runs.Except(inside)];
        var words = (
            Start: inside is [var first, ..] ? Math.Min(range.Start, first.Start) : range.Start,
            End: inside is [.., var last] ? Math.Max(range.End, last.End) : range.End);
        var outer = (
            Start: Math.Min(words.Start, range.Start - range.Asterisks),
            End: Math.Max(words.End, range.End + range.Asterisks));
        return (
            [.. outside.Where(run => run.Start < outer.Start).Select(run => (run.Start, Math.Min(run.End, outer.Start))).Where(IsMarker)],
            inside,
            [.. outside.Where(run => run.End > outer.End).Select(run => (Math.Max(run.Start, outer.End), run.End)).Where(IsMarker)],
            words,
            outer);

        bool IsInside((int Start, int End) run) => run.End > range.Start && run.Start < range.End;
        bool IsMarker((int Start, int End) run) => HasMarker(run.End - run.Start, marker);
    }

    /// <summary>
    /// The asterisks with this marker on a line that belong together two by two; others, as in <c>2 * 3</c>, are text.
    /// </summary>
    private static List<((int Start, int End) Opening, (int Start, int End) Closing)> PairsOnLine(
        string text, int start, int end, string marker)
    {
        var lineStart = LineStart(text, start);
        var lineEnd = text.IndexOf('\n', end) is var next && next >= 0 ? next : text.Length;
        var wordsStart = lineStart + LineMarkers().Match(text[lineStart..lineEnd]).Length;
        var openings = new Stack<(int Start, int End)>();
        var pairs = new List<((int Start, int End) Opening, (int Start, int End) Closing)>();
        foreach (var match in UnescapedAsteriskRuns().Matches(text[wordsStart..lineEnd]).Where(match => HasMarker(match.Length, marker)))
        {
            var run = (Start: wordsStart + match.Index, End: wordsStart + match.Index + match.Length);
            var follows = run.Start > 0 && !char.IsWhiteSpace(text[run.Start - 1]);
            var precedes = run.End < text.Length && !char.IsWhiteSpace(text[run.End]);
            if (follows && openings.TryPop(out var opening))
            {
                pairs.Add((opening, run));
            }
            else if (precedes)
            {
                openings.Push(run);
            }
        }

        return pairs;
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
    /// how many there are on each side. Those of the pressed button count only when they belong together.
    /// </summary>
    private static (int Start, int End, int Asterisks) WithEmphasis(string text, int start, int end, string marker)
    {
        var selected = text[start..end];
        var coreStart = start + AsterisksAtStart(selected);
        var coreEnd = end - AsterisksAtEnd(selected);
        if (coreStart < coreEnd && IsPairAround(marker))
        {
            return (coreStart, coreEnd, AsterisksAround(text, coreStart, coreEnd));
        }

        var (wordsStart, wordsEnd) = coreStart < coreEnd && IsPairAround(marker == "*" ? "**" : "*")
            ? (coreStart, coreEnd)
            : (start, end);
        var asterisks = AsterisksAround(text, wordsStart, wordsEnd);
        var italic = asterisks % 2;
        return (wordsStart, wordsEnd, start == end ? asterisks : marker == "*" ? asterisks - italic : italic);

        bool IsPairAround(string kind) => PairsOnLine(text, start, end, kind)
            .Exists(pair => pair.Opening.End == coreStart && pair.Closing.Start == coreEnd)
            || IsAroundLoneMarker(text, coreStart, coreEnd, kind);
    }

    /// <summary>Whether the words have the marker on both sides and one as text among them, as in <c>*2*50 credits*</c>.</summary>
    private static bool IsAroundLoneMarker(string text, int start, int end, string marker) =>
        HasMarker(AsterisksAround(text, start, end), marker)
        && UnescapedAsteriskRuns().Matches(text[start..end]).Count(run => HasMarker(run.Length, marker)) % 2 == 1;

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
        (int Start, int Quotes, int Indent, string Markers)[] lines =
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
            var markersStart = line.Start + line.Quotes + (line.Markers.Length == 0 ? 0 : line.Indent);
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

    private static (int Start, int Quotes, int Indent, string Markers) WithMarkers(string text, int start, int end)
    {
        var match = ListMarkers().Match(text[start..end]);
        return (start, match.Groups["quotes"].Length, match.Groups["indent"].Length, match.Groups["markers"].Value);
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

    /// <summary>
    /// A line's quote markers, which stay first, the spaces after them, and its list and heading markers; a number after
    /// another marker is text.
    /// </summary>
    [GeneratedRegex(@"^(?<quotes>(?:\s*> ?)*)(?<indent>\s*)(?<markers>(?:(?:[-*+]|#{1,6}|[0-9]{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)")]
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
