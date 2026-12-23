using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

/// <summary>The toolbar's wiring; its rules are tested in the markdown-toolbar-actions library (SPEC-60).</summary>
public sealed class ContentBodyEditorTests
{
    [Theory]
    [InlineData(nameof(ContentBodyEditor.BoldCommand), "Owes **me** 200")]
    [InlineData(nameof(ContentBodyEditor.ItalicCommand), "Owes *me* 200")]
    [InlineData(nameof(ContentBodyEditor.HeadingCommand), "## Owes me 200")]
    [InlineData(nameof(ContentBodyEditor.BulletedListCommand), "- Owes me 200")]
    [InlineData(nameof(ContentBodyEditor.NumberedListCommand), "1. Owes me 200")]
    public async Task EachButtonChangesTheSelectedText(string command, string expected)
    {
        var editor = EditorWith("Owes me 200", 5, 7);

        await CommandOf(editor, command).ExecuteAsync();

        Assert.Equal(expected, editor.Body);
    }

    [Fact]
    public async Task AButtonSelectsWhatTheToolbarLibrarySelects()
    {
        var editor = EditorWith("one\ntwo", 1, 5);

        await editor.BulletedListCommand.ExecuteAsync();

        Assert.Equal((0, 11), (editor.SelectionStart, editor.SelectionEnd));
    }

    [Fact]
    public async Task APressLeavesAloneATextChangedWhileItRan()
    {
        var editor = EditorWith("Owes me 200", 5, 7);

        var pressing = editor.BoldCommand.ExecuteAsync();
        editor.Body = "Owes me 300";
        await pressing;

        Assert.Equal("Owes me 300", editor.Body);
    }

    [Fact]
    public async Task APressMadeWhileAnotherRunsWorksOnItsResult()
    {
        var editor = EditorWith("Owes me 200", 5, 7);

        await Task.WhenAll(editor.BoldCommand.ExecuteAsync(), editor.ItalicCommand.ExecuteAsync());

        Assert.Equal("Owes ***me*** 200", editor.Body);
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

    private static AsyncCommand CommandOf(ContentBodyEditor editor, string command) => command switch
    {
        nameof(ContentBodyEditor.BoldCommand) => editor.BoldCommand,
        nameof(ContentBodyEditor.ItalicCommand) => editor.ItalicCommand,
        nameof(ContentBodyEditor.HeadingCommand) => editor.HeadingCommand,
        nameof(ContentBodyEditor.BulletedListCommand) => editor.BulletedListCommand,
        _ => editor.NumberedListCommand,
    };
}
