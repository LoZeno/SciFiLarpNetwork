using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

/// <summary>The toolbar's wiring; its rules are tested in the MarkdownActions library (SPEC-57).</summary>
public sealed class ContentBodyEditorTests
{
    [Theory]
    [InlineData(nameof(ContentBodyEditor.BoldCommand), "Owes **me** 200")]
    [InlineData(nameof(ContentBodyEditor.ItalicCommand), "Owes *me* 200")]
    [InlineData(nameof(ContentBodyEditor.HeadingCommand), "## Owes me 200")]
    [InlineData(nameof(ContentBodyEditor.BulletedListCommand), "- Owes me 200")]
    [InlineData(nameof(ContentBodyEditor.NumberedListCommand), "1. Owes me 200")]
    public void EachButtonChangesTheSelectedText(string command, string expected)
    {
        var editor = EditorWith("Owes me 200", 5, 7);

        CommandOf(editor, command).Execute(null);

        Assert.Equal(expected, editor.Body);
    }

    [Fact]
    public void AButtonSelectsWhatTheToolbarLibrarySelects()
    {
        var editor = EditorWith("one\ntwo", 1, 5);

        editor.BulletedListCommand.Execute(null);

        Assert.Equal((0, 11), (editor.SelectionStart, editor.SelectionEnd));
    }

    private static ContentBodyEditor EditorWith(string body, int selectionStart, int selectionEnd) =>
        new(
            key => key,
            maximumBodyLength: 1_000,
            maximumMedia: 5,
            () => Task.FromResult<MediaChoice?>(null),
            _ => null,
            _ => Task.FromResult(false),
            _ => { })
        {
            Body = body,
            SelectionStart = selectionStart,
            SelectionEnd = selectionEnd,
        };

    private static DelegateCommand CommandOf(ContentBodyEditor editor, string command) => command switch
    {
        nameof(ContentBodyEditor.BoldCommand) => editor.BoldCommand,
        nameof(ContentBodyEditor.ItalicCommand) => editor.ItalicCommand,
        nameof(ContentBodyEditor.HeadingCommand) => editor.HeadingCommand,
        nameof(ContentBodyEditor.BulletedListCommand) => editor.BulletedListCommand,
        _ => editor.NumberedListCommand,
    };
}
