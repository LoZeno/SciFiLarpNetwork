namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static class ContentBodyEdits
{
    /// <summary>
    /// Puts <paramref name="marker"/>, <c>**</c> for bold or <c>*</c> for italic, on both sides of the selected words, or
    /// takes it away, by the rules of the toolbar library shared with the web client (SPEC-57).
    /// </summary>
    public static ContentBodyEdit Wrap(string text, int selectionStart, int selectionEnd, string marker) =>
        MarkdownToolbarScript.Press(
            marker switch
            {
                "**" => "bold",
                "*" => "italic",
                _ => throw new ArgumentOutOfRangeException(nameof(marker), marker, "Only ** and * are toolbar markers."),
            },
            text,
            selectionStart,
            selectionEnd);

    /// <summary>
    /// Starts every line the selection touches with <paramref name="prefix"/>, <c>## </c> for a heading, <c>- </c> for a
    /// bulleted list or the line's number for a numbered one, or takes it away, by the rules of the toolbar library
    /// shared with the web client (SPEC-57).
    /// </summary>
    public static ContentBodyEdit PrefixLines(string text, int selectionStart, int selectionEnd, Func<int, string> prefix) =>
        MarkdownToolbarScript.Press(
            prefix(1) switch
            {
                "## " => "heading",
                "- " => "bulletedList",
                "1. " => "numberedList",
                var other => throw new ArgumentOutOfRangeException(nameof(prefix), other, "Only ## , - and numbers are toolbar prefixes."),
            },
            text,
            selectionStart,
            selectionEnd);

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

    private static (int Start, int End) Order(string text, int selectionStart, int selectionEnd)
    {
        var start = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        return (start, end);
    }
}
