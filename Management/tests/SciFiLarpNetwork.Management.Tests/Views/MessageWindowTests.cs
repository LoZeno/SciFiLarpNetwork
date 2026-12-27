using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Messages;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.ContentBodies;
using SciFiLarpNetwork.Management.Views.Messages;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class MessageWindowTests
{
    [Fact]
    public Task MainWindowShowsTheMessagesScreenWhenItsEntryIsSelected() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", FakeMessageApi.KiraInboxId, FakeMessageApi.OdoInboxId);
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.GetVisualDescendants().OfType<MessageScreenView>().Single().IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task AnnouncedMessageKeepsTheOpenMessageShown() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", FakeMessageApi.KiraInboxId, FakeMessageApi.OdoInboxId);
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.Messages!.SelectedMessage = viewModel.Messages.Messages[0];
        Dispatcher.UIThread.RunJobs();

        await api.AnnounceAsync(api.AddMessage("Newest", FakeMessageApi.OdoInboxId, FakeMessageApi.KiraInboxId));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Supply run", viewModel.Messages.DetailTitle);
        window.Close();
    });

    private static readonly string[] ToolbarLabels = ["Bold", "Italic", "Heading", "Bulleted list", "Numbered list", "Insert picture or video"];

    [Fact]
    public Task OpenedMessageShowsItsTextAsPlayersWillSeeIt() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeMessageApi();
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), FakeMessageApi.KiraInboxId, [FakeMessageApi.OdoInboxId], "Supply run",
            "**Meet** at the dock.", DateTimeOffset.UnixEpoch, null));
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        viewModel.Messages!.SelectedMessage = viewModel.Messages.Messages[0];
        Dispatcher.UIThread.RunJobs();

        var text = window.GetVisualDescendants().OfType<MessageScreenView>().Single()
            .GetVisualDescendants().OfType<FormattedTextBlock>().Single();
        Assert.Equal(
            new { Text = (string?)"Meet at the dock.", FirstIsBold = true },
            new { Text = text.Inlines?.Text, FirstIsBold = text.Inlines![0].FontWeight == Avalonia.Media.FontWeight.Bold });
        window.Close();
    });

    [Fact]
    public Task EditorWindowShowsTheToolbarAndThePreview() => AvaloniaUi.Run(async () =>
    {
        var dialogs = new FakeMessageDialogs();
        var screen = new MessageScreenViewModel(new FakeMessageApi(), new JsonLocalizer(), dialogs, "http://localhost/api", "en",
            FakeMessageApi.MessagesHref);
        await screen.LoadAsync();
        await screen.NewMessageCommand.ExecuteAsync();
        dialogs.LastEditor!.BodyEditor.Body = "# Dock";
        var window = new MessageEditorWindow(dialogs.LastEditor);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var buttons = window.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string).ToArray();
        var preview = window.GetVisualDescendants().OfType<ContentPreviewView>().Single();
        Assert.Equal(
            new { Toolbar = true, Previewed = (string?)"Dock" },
            new
            {
                Toolbar = ToolbarLabels.All(buttons.Contains),
                Previewed = preview.GetVisualDescendants().OfType<FormattedTextBlock>().Single().Inlines?.Text
            });
        window.Close();
    });

    [Fact]
    public Task MessageWindowListsTheReplyRecipient() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", FakeMessageApi.KiraInboxId, FakeMessageApi.OdoInboxId);
        MessageEditorWindow? shown = null;
        var dialogs = new FakeMessageDialogs
        {
            OnMessageEditor = editor =>
            {
                shown = new MessageEditorWindow(editor);
                shown.Show();
                Dispatcher.UIThread.RunJobs();
                return Task.CompletedTask;
            }
        };
        var screen = new MessageScreenViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakeMessageApi.MessagesHref);
        await screen.LoadAsync();
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        var recipients = shown!.GetVisualDescendants().OfType<ListBox>()
            .Single(list => Equals(list.ItemsSource, dialogs.LastEditor!.Recipients));
        Assert.Equal(["1 - Kira [#kira@core]"], recipients.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text));
        shown?.Close();
    });

    private static MainWindowViewModel CreateViewModel(FakeMessageApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
