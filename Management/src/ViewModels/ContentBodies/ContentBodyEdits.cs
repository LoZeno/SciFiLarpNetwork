namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>The Markdown changes the story editor's toolbar makes to the selected text.</summary>
public static class ContentBodyEdits
{
    /// <summary>
    /// Presses a toolbar button on the text and its selection, by the rules of the toolbar library shared with the web
    /// client (SPEC-57). The selection may be given backwards.
    /// </summary>
    public static ContentBodyEdit Press(ToolbarButton button, string text, int selectionStart, int selectionEnd) =>
        MarkdownToolbarScript.Press(ButtonName(button), text, selectionStart, selectionEnd);

    private static string ButtonName(ToolbarButton button) => button switch
    {
        ToolbarButton.Bold => "bold",
        ToolbarButton.Italic => "italic",
        ToolbarButton.Heading => "heading",
        ToolbarButton.BulletedList => "bulletedList",
        ToolbarButton.NumberedList => "numberedList",
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Not a toolbar button."),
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

    private static (int Start, int End) Order(string text, int selectionStart, int selectionEnd)
    {
        var start = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        return (start, end);
    }
}
