using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SvgControl = Avalonia.Svg.Skia.Svg;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Networks;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.Converters;
using SciFiLarpNetwork.Management.Views.Networks;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class NetworkCatalogWindowTests
{
    [Fact]
    public Task NewNetworkOpensTheNetworkDialogOverTheOwner() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var catalog = CreateCatalog(new WindowNetworkDialogService(() => owner));
        await catalog.LoadAsync();

        var running = catalog.NewNetworkCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();
        var title = dialog.Title;
        dialog.Close();
        await running;

        Assert.Equal(new { Type = typeof(NetworkEditorWindow), Title = (string?)"New network" }, new { Type = dialog.GetType(), Title = title });
    });

    [Fact]
    public Task SavingTheNetworkDialogClosesIt() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var catalog = CreateCatalog(new WindowNetworkDialogService(() => owner));
        await catalog.LoadAsync();
        var running = catalog.NewNetworkCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var editor = (NetworkEditorViewModel)owner.OwnedWindows.Single().DataContext!;
        editor.Code = "rim";
        editor.Name = "Outer Rim";

        await editor.SaveCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.Empty(owner.OwnedWindows);
    });

    [Fact]
    public Task NetworkConfirmationUsesTheConfirmationWindow() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var asking = new WindowNetworkDialogService(() => owner)
            .ConfirmAsync(new ConfirmationRequest("Please confirm", "Disable?", "Disable", "Cancel"));
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();

        dialog.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new { Type = typeof(ConfirmationWindow), Confirmed = false }, new { Type = dialog.GetType(), Confirmed = await asking });
    });

    [Fact]
    public Task ImageConverterDecodesAPng() => AvaloniaUi.Run(() =>
    {
        var bitmap = ImageBytesConverter.Instance.Convert(TinyPng(), typeof(object), null, CultureInfo.InvariantCulture);

        Assert.Equal(new PixelSize(1, 1), ((Bitmap)bitmap!).PixelSize);
    });

    [Theory]
    [InlineData(null)]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3 })]
    public Task ImageConverterShowsNothingForMissingOrBrokenImages(byte[]? content) => AvaloniaUi.Run(() =>
    {
        Assert.Null(ImageBytesConverter.Instance.Convert(content, typeof(object), null, CultureInfo.InvariantCulture));
    });

    [Fact]
    public Task ImageConverterShowsNothingForAPngThatDeclaresAHugeSize() => AvaloniaUi.Run(() =>
    {
        byte[] hostile =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0xEA, 0x60, 0x00, 0x00, 0xEA, 0x60, 0x08, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        ];

        Assert.Null(ImageBytesConverter.Instance.Convert(hostile, typeof(object), null, CultureInfo.InvariantCulture));
    });

    [Fact]
    public Task ImageConverterCannotConvertBack() => AvaloniaUi.Run(() =>
    {
        Assert.Throws<NotSupportedException>(() =>
            ImageBytesConverter.Instance.ConvertBack(null, typeof(byte[]), null, CultureInfo.InvariantCulture));
    });

    [Fact]
    public Task MainWindowShowsTheNetworksScreenWhenItsEntryIsSelected() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNetworkApi();
        api.AddNetwork("rim", "Outer Rim");
        var viewModel = new MainWindowViewModel(
            api,
            new NullSettingsStore(),
            new JsonLocalizer(),
            new FakeCatalogDialogs(),
            new FakeNetworkDialogs(),
            new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(),
            new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(),
            new ManagementSettings());
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.GetVisualDescendants().OfType<NetworkCatalogView>().Single().IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task NetworkEditorWindowShowsThePreviewImage() => AvaloniaUi.Run(() =>
    {
        var window = OpenEditorWindowWithImage(TinyPng());

        var image = window.GetVisualDescendants().OfType<Image>().Single();

        Assert.Equal(new PixelSize(1, 1), ((Bitmap)image.Source!).PixelSize);
        window.Close();
    });

    [Fact]
    public Task NetworkEditorWindowShowsTheThemeBackgroundWhenTheNetworkHasNoImage() => AvaloniaUi.Run(async () =>
    {
        var window = OpenEditorWindowWithImage(null);
        var background = ThemeBackground(window);

        var loaded = await WaitUntilLoadedAsync(background);

        Assert.Equal(new { Visible = true, Loaded = true }, new { Visible = background.IsEffectivelyVisible, Loaded = loaded });
        window.Close();
    });

    [Fact]
    public Task NetworkEditorWindowHidesTheThemeBackgroundBehindAnUploadedImage() => AvaloniaUi.Run(() =>
    {
        var window = OpenEditorWindowWithImage(TinyPng());

        Assert.False(ThemeBackground(window).IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task EveryThemeBackgroundIsBundled() => AvaloniaUi.Run(() =>
    {
        string[] themes = ["blue", "red", "green", "yellow", "amber", "grey", "purple"];

        var missing = themes
            .Select(theme => new NetworkThemeChoice(theme, theme).Look.Background)
            .Where(path => !AssetLoader.Exists(new Uri(path)));

        Assert.Empty(missing);
    });

    /// <summary>The SVG control loads its file in the background, so the picture appears a little after the window opens.</summary>
    private static async Task<bool> WaitUntilLoadedAsync(SvgControl svg)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (svg.SkSvg?.Picture is null && DateTime.UtcNow < deadline)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }

        return svg.SkSvg?.Picture is not null;
    }

    private static SvgControl ThemeBackground(Window window) =>
        window.GetVisualDescendants().OfType<SvgControl>().Single(control => control.Name == "ThemeBackground");

    private static NetworkEditorWindow OpenEditorWindowWithImage(byte[]? content)
    {
        var api = new FakeNetworkApi();
        var network = api.AddNetwork("rim", "Outer Rim");
        if (content is not null)
        {
            api.AddImage(network, content);
        }

        NetworkEditorWindow? shown = null;
        var dialogs = new FakeNetworkDialogs
        {
            OnNetworkEditor = editor =>
            {
                shown = new NetworkEditorWindow(editor);
                shown.Show();
                Dispatcher.UIThread.RunJobs();
                return Task.CompletedTask;
            }
        };
        var catalog = new NetworkCatalogViewModel(api, new JsonLocalizer(), dialogs, "http://localhost:5000/api", "en", FakeNetworkApi.NetworksHref);
        catalog.LoadAsync().GetAwaiter().GetResult();
        catalog.SelectedNetwork = catalog.Networks[0];
        catalog.EditNetworkCommand.ExecuteAsync().GetAwaiter().GetResult();
        return shown!;
    }

    /// <summary>A valid 1 × 1 pixel PNG file.</summary>
    private static byte[] TinyPng() =>
        Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private static Window ShowOwner()
    {
        var owner = new Window();
        owner.Show();
        return owner;
    }

    private static NetworkCatalogViewModel CreateCatalog(INetworkDialogService dialogs) =>
        new(new FakeNetworkApi(), new JsonLocalizer(), dialogs, "http://localhost:5000/api", "en", FakeNetworkApi.NetworksHref);
}
