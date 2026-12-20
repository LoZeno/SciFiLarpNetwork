using System.Text.RegularExpressions;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static partial class ContentBodyEdits
{
    /// <summary>
    /// Puts <paramref name="marker"/> on both sides of the selected words, such as <c>**</c> for bold; with nothing but
    /// spaces selected the caret ends up between the two markers, ready for typing. Markdown reads no emphasis around
    /// outer spaces, across paragraphs or around a list marker, so each line is marked by itself and those stay outside.
    /// Pictures, dividers and code blocks stay as they are.
    /// </summary>
    public static ContentBodyEdit Wrap(string text, int selectionStart, int selectionEnd, string marker)
    {
        var (start, end) = Order(text, selectionStart, selectionEnd);
        (int Start, int End)[] words = [.. SelectedWords(text, start, end)];
        if (words.Length == 0)
        {
            if (!string.IsNullOrWhiteSpace(text[start..end]))
            {
                return new ContentBodyEdit(text, start, end);
            }

            words = [(end, end)];
        }

        var wrapped = Enumerable.Reverse(words).Aggregate(text, (body, range) =>
            $"{body[..range.Start]}{marker}{body[range.Start..range.End]}{marker}{body[range.End..]}");
        return new ContentBodyEdit(wrapped, words[0].Start + marker.Length,
            words[^1].End + marker.Length * (2 * words.Length - 1));
    }

    /// <summary>
    /// Starts every line the selection touches with the prefix for its position, counting from 1, such as <c>- </c>
    /// for a bulleted list or <c>1. </c> for a numbered one; blank lines between selected ones stay blank. Selected lines
    /// stay selected; a caret stays where it was in its line, so typing goes on.
    /// </summary>
    public static ContentBodyEdit PrefixLines(string text, int selectionStart, int selectionEnd, Func<int, string> prefix)
    {
        var (start, end) = Order(text, selectionStart, selectionEnd);
        var firstLine = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var endsAfterLine = end > start && text[end - 1] == '\n';
        var lastLineEnd = text.IndexOf('\n', endsAfterLine ? end - 1 : end) is var after && after >= 0 ? after : text.Length;
        var lines = text[firstLine..lastLineEnd].Split('\n');
        var position = 0;
        var prefixed = string.Join('\n', lines.Select(line =>
            lines.Length > 1 && string.IsNullOrWhiteSpace(line) ? line : prefix(++position) + line));
        var changed = $"{text[..firstLine]}{prefixed}{text[lastLineEnd..]}";
        var caret = start + prefix(1).Length;
        return start == end
            ? new ContentBodyEdit(changed, caret, caret)
            : new ContentBodyEdit(changed, firstLine, firstLine + prefixed.Length);
    }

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
        foreach (var line in EmphasisableLines(text))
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

    /// <summary>The lines without their markers, leaving out pictures, dividers and code blocks.</summary>
    private static IEnumerable<(int Start, int End)> EmphasisableLines(string text)
    {
        var openFence = string.Empty;
        var lineStart = 0;
        foreach (var line in text.Split('\n'))
        {
            var markers = LineMarkers().Match(line).Length;
            var words = line[markers..].Trim();
            var fence = CodeFence().Match(words).Value;
            if (openFence.Length > 0)
            {
                openFence = fence == openFence ? string.Empty : openFence;
            }
            else if (fence.Length > 0)
            {
                openFence = fence;
            }
            else if (!Divider().IsMatch(line.Trim()) && !OnlyPicture().IsMatch(words))
            {
                yield return (lineStart + markers, lineStart + line.Length);
            }

            lineStart += line.Length + 1;
        }
    }

    /// <summary>The list, quote and heading markers at the start of a line.</summary>
    [GeneratedRegex(@"^\s*(?:(?:[-*+>]|#{1,6}|[0-9]{1,9}[.)]) )*")]
    private static partial Regex LineMarkers();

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
