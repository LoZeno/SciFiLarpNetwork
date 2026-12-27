using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;
using SciFiLarpNetwork.Management.Views.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class HackingPlugWindowTests
{
    /// <summary>The list control clears its selection when its rows are replaced, so this is checked in a real list.</summary>
    [Fact]
    public Task ReloadKeepsThePlugSelected() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeHackingPlugApi();
        api.Add("Needle");
        api.Add("Spike").Uses.Add(("Kira", "inbox"));
        var screen = new HackingPlugScreenViewModel(api, new JsonLocalizer(), new FakeHackingPlugDialogs(),
            "http://localhost/api", "en", FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        var window = new Window { Width = 1080, Height = 720, DataContext = screen, Content = new HackingPlugScreenView() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = window.GetVisualDescendants().OfType<ListBox>().Single();
        list.SelectedIndex = 1;

        await screen.ReloadCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(("Spike", "Kira"), ((list.SelectedItem as HackingPlugListItem)?.Name, screen.Uses.Single().Character));
        window.Close();
    });

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(1, false, true)]
    public Task EditorShowsTheFieldsOfTheChosenKind(int kind, bool hasLevel, bool hasBoost) => AvaloniaUi.Run(() =>
    {
        var window = new HackingPlugEditorWindow(Editor("en"));
        window.Show();

        window.FindControl<ComboBox>("KindBox")!.SelectedIndex = kind;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((hasLevel, hasBoost), (
            window.FindControl<StackPanel>("GuaranteeFields")!.IsEffectivelyVisible,
            window.FindControl<StackPanel>("BoostFields")!.IsEffectivelyVisible));
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task SaveCanFinishAfterItsWindowIsClosed() => AvaloniaUi.Run(async () =>
    {
        var answer = new TaskCompletionSource<bool>();
        var editor = new HackingPlugEditorViewModel(new JsonLocalizer(), "en", "hackingPlugs.new", _ => answer.Task)
        {
            Name = "Spike",
            LevelText = "3"
        };
        var window = new HackingPlugEditorWindow(editor);
        window.Show();
        var save = editor.SaveCommand.ExecuteAsync();
        window.Close();

        answer.SetResult(true);
        await save;

        Assert.Equal((true, null), (editor.IsSaved, editor.ErrorMessage));
    });

    [Fact]
    public Task EditorHidesTheUsesOfAPermanentPlug() => AvaloniaUi.Run(() =>
    {
        var window = new HackingPlugEditorWindow(Editor("en"));
        window.Show();

        window.FindControl<ComboBox>("UsageModeBox")!.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.FindControl<StackPanel>("UsesFields")!.IsEffectivelyVisible);
        window.Close();
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task CodeFitsInItsWindow(string locale) => AvaloniaUi.Run(async () =>
    {
        var api = new FakeHackingPlugApi();
        api.Add(new string('W', 64));
        var dialogs = new FakeHackingPlugDialogs();
        var screen = new HackingPlugScreenViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", locale,
            FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        screen.SelectedPlug = screen.Plugs[0];
        await screen.RegenerateCodeCommand.ExecuteAsync();
        var window = new HackingPlugCodeWindow(dialogs.LastCode!);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var code = window.FindControl<SelectableTextBlock>("CodeText")!;

        Assert.True(code.DesiredSize.Width < ((Control)code.Parent!).Bounds.Width);
        window.Close();
    });

    private static HackingPlugEditorViewModel Editor(string locale) =>
        new(new JsonLocalizer(), locale, "hackingPlugs.new", _ => Task.FromResult(true));
}
