using SciFiLarpNetwork.Management.Views.News;
using SciFiLarpNetwork.Management.Views.CardTemplates;
using SciFiLarpNetwork.Management.Views.LarpEvents;
using Avalonia.Controls.ApplicationLifetimes;
using SciFiLarpNetwork.Management.Views.Messages;
using SciFiLarpNetwork.Management.Views.Players;
using NSubstitute;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Application;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.Networks;
using SciFiLarpNetwork.Management.Views.Skills;

namespace SciFiLarpNetwork.Management.Tests.Application;

public sealed class DesktopApplicationBootstrapperTests
{
    [Fact]
    public Task ConfigureWithDesktopLifetimeCreatesAndAssignsMainWindow() => AvaloniaUi.Run(() =>
    {
        var viewModel = new MainWindowViewModel(
            Substitute.For<IManagementApiClient>(),
            new NullSettingsStore(),
            new JsonLocalizer(),
            new WindowCatalogDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowNetworkDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowPlayerDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowCardTemplateDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowLarpEventDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowMessageDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new WindowNewsDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new SciFiLarpNetwork.Management.Views.Items.WindowItemDialogService(() => throw new InvalidOperationException("No dialog is expected.")),
            new ManagementSettings());
        var window = new MainWindow(viewModel);
        var lifetime = new ClassicDesktopStyleApplicationLifetime();
        var bootstrapper = new DesktopApplicationBootstrapper(() => window);

        bootstrapper.Configure(lifetime);

        Assert.Same(window, lifetime.MainWindow);
    });

    [Fact]
    public Task ConfigureWithoutDesktopLifetimeDoesNotCreateMainWindow() => AvaloniaUi.Run(() =>
    {
        var factoryCalled = false;
        var bootstrapper = new DesktopApplicationBootstrapper(() =>
        {
            factoryCalled = true;
            throw new InvalidOperationException("The desktop window must not be created.");
        });
        bootstrapper.Configure(null);
        Assert.False(factoryCalled);
    });
}
