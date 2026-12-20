using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.Views.ContentBodies;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class ContentBodyEditorViewTests
{
    [Fact]
    public Task ClickingBoldMarksTheWordSelectedInTheTextBox() => AvaloniaUi.Run(async () =>
    {
        var (window, editor, textBox) = Show("## Test this news\n\nWe're trying");
        Select(textBox, "trying");

        Click(window, "bold");
        await UntilChanged(editor, "## Test this news\n\nWe're trying");

        Assert.Equal("## Test this news\n\nWe're **trying**", editor.Body);
        window.Close();
    });

    private static (Window Window, ContentBodyEditor Editor, TextBox TextBox) Show(string body)
    {
        var editor = new ContentBodyEditor(
            key => key.Split('.')[^1],
            maximumBodyLength: 10_000,
            maximumMedia: 10,
            () => Task.FromResult<MediaChoice?>(null),
            _ => null,
            _ => Task.FromResult(false),
            _ => { })
        { Body = body };
        var window = new Window { Width = 900, Height = 700, Content = new ContentBodyEditorView { DataContext = editor } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, editor, window.GetVisualDescendants().OfType<TextBox>().Single());
    }

    private static void Select(TextBox textBox, string words)
    {
        textBox.Focus();
        var start = textBox.Text!.IndexOf(words, StringComparison.Ordinal);
        textBox.SelectionStart = start;
        textBox.SelectionEnd = start + words.Length;
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilChanged(ContentBodyEditor editor, string body)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (editor.Body == body && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Click(Window window, string label)
    {
        var button = window.GetVisualDescendants().OfType<Button>().First(button => Equals(button.Content, label));
        var centre = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
