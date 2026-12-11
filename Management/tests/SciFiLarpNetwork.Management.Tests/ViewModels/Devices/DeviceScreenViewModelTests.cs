using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.Devices;
using SciFiLarpNetwork.Management.ViewModels.Networks;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Devices;

public sealed class DeviceScreenViewModelTests
{
    [Fact]
    public async Task LoadListsEachDeviceWithItsNetworksAndWhoRegisteredIt()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0], api.Networks[1]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        var time = api.Devices[0].RegisteredAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        Assert.Equal(
            [("Lab terminal", "Public Net, Alpha Group", time, "operator")],
            screen.Devices.Select(device => (device.Name, string.Join(", ", device.Networks.Select(network => network.Title)),
                device.RegisteredAt, device.RegisteredBy)));
    }

    [Fact]
    public async Task DevicesAreListedInNameOrder()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Zeta terminal", api.Networks[0]);
        api.AddDevice("Alpha terminal", api.Networks[0]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal(["Alpha terminal", "Zeta terminal"], screen.Devices.Select(device => device.Name));
    }

    [Fact]
    public async Task ADisabledNetworkIsMarked()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.Networks[1].IsEnabled = false;
        api.AddDevice("Lab terminal", api.Networks[1]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal("Alpha Group (Disabled)", screen.Devices.Single().Networks.Single().Title);
    }

    [Fact]
    public async Task EachNetworkIsFilledWithItsThemeColour()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0], api.Networks[1]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal(
            [new NetworkThemeChoice("blue", "Blue").Look.Base, new NetworkThemeChoice("red", "Red").Look.Base],
            screen.Devices.Single().Networks.Select(network => network.Look.Base));
    }

    [Fact]
    public async Task LoadListsUnusedCodesWithWhoIssuedThemAndTheirExpiry()
    {
        var api = FakeDeviceApi.WithNetworks();
        var code = api.AddCode(api.Networks[1]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal(
            [("Alpha Group", "operator", code.ExpiresAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture))],
            screen.Codes.Select(row => (row.Networks.Single().Title, row.IssuedBy, row.ExpiresAt)));
    }

    [Fact]
    public async Task EmptyListsSayTheyAreEmpty()
    {
        var screen = CreateScreen(FakeDeviceApi.WithNetworks());

        await screen.LoadAsync();

        Assert.Equal(
            ("No devices are registered yet.", "No unused codes."),
            (screen.DevicesPlaceholder, screen.CodesPlaceholder));
    }

    [Fact]
    public async Task ItalianShowsItalianHeadings()
    {
        var screen = CreateScreen(FakeDeviceApi.WithNetworks(), locale: "it");

        await screen.LoadAsync();

        Assert.Equal(("Dispositivi registrati", "Codici di registrazione non usati"), (screen.DevicesHeading, screen.CodesHeading));
    }

    [Fact]
    public async Task AdministratorsGetEveryCommand()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0]);
        api.AddCode(api.Networks[0]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal(
            [true, true, true, true],
            [
                screen.IssueCodeCommand.CanExecute(null),
                screen.Devices[0].EditNetworksCommand.CanExecute(null),
                screen.Devices[0].UnregisterCommand.CanExecute(null),
                screen.Codes[0].CancelCommand.CanExecute(null)
            ]);
    }

    [Fact]
    public async Task ReadersSeeTheListsWithoutCommands()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.IsAdministrator = false;
        api.AddDevice("Lab terminal", api.Networks[0]);
        api.AddCode(api.Networks[0]);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        Assert.Equal(
            [false, false, false, false, false, false],
            [
                screen.CanWrite,
                screen.IssueCodeCommand.CanExecute(null),
                screen.Devices[0].CanChange,
                screen.Devices[0].EditNetworksCommand.CanExecute(null),
                screen.Devices[0].UnregisterCommand.CanExecute(null),
                screen.Codes[0].CanChange
            ]);
    }

    [Fact]
    public async Task IssuingStartsWithOnlyTheDefaultNetworkSelected()
    {
        var dialogs = new FakeDeviceDialogs();
        var screen = await LoadedScreenAsync(FakeDeviceApi.WithNetworks(), dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal(
            [("Public Net", true), ("Alpha Group", false)],
            dialogs.LastEditor!.Networks.Select(network => (network.Name, network.IsSelected)));
    }

    [Fact]
    public async Task IssuingShowsTheHintWithTheDefaultNetworkName()
    {
        var dialogs = new FakeDeviceDialogs();
        var screen = await LoadedScreenAsync(FakeDeviceApi.WithNetworks(), dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.StartsWith("Public terminals should all have the Public Net network selected", dialogs.LastEditor!.Hint,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task IssuingSendsTheSelectedNetworks()
    {
        var api = FakeDeviceApi.WithNetworks();
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => SelectAllAndSaveAsync(editor) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal(
            [.. api.Networks.Select(network => network.Id)],
            JsonDocument.Parse(api.Requests.Single().Body!).RootElement.GetProperty("networkIds").Deserialize<Guid[]>()!);
    }

    [Fact]
    public async Task AnIssuedCodeIsShownWithItsExpiry()
    {
        var api = FakeDeviceApi.WithNetworks();
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        var expiry = api.Codes.Single().ExpiresAtUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture);
        Assert.Equal(("ABCD-EFGH", $"Expires at {expiry}."), (dialogs.LastIssuedCode!.Code, dialogs.LastIssuedCode.ExpiresText));
    }

    [Fact]
    public async Task AnIssuedCodeIsShownEvenWhenTheListsCannotReload()
    {
        var api = FakeDeviceApi.WithNetworks();
        var dialogs = new FakeDeviceDialogs
        {
            OnEditor = editor =>
            {
                api.ReadFailure = new HttpRequestException("The connection dropped.");
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal("ABCD-EFGH", dialogs.LastIssuedCode?.Code);
    }

    [Fact]
    public async Task AnIssuedCodeIsListedAsUnused()
    {
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(FakeDeviceApi.WithNetworks(), dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Single(screen.Codes);
    }

    [Fact]
    public async Task CancellingTheIssueDialogIssuesNothing()
    {
        var api = FakeDeviceApi.WithNetworks();
        var dialogs = new FakeDeviceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal((0, null), (api.Requests.Count, dialogs.LastIssuedCode));
    }

    [Fact]
    public async Task CopyPutsTheCodeOnTheClipboard()
    {
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(FakeDeviceApi.WithNetworks(), dialogs);
        await screen.IssueCodeCommand.ExecuteAsync();

        await dialogs.LastIssuedCode!.CopyCommand.ExecuteAsync();

        Assert.Equal(("ABCD-EFGH", "Copied."), (string.Join(",", dialogs.Copied), dialogs.LastIssuedCode.CopyStatus));
    }

    [Fact]
    public async Task ANetworkDisabledWhileIssuingIsTakenOutOfTheDialog()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.Failures["issue-registration-code"] = new ManagementApiException("errors.networkUnavailable", HttpStatusCode.Conflict);
        api.OnFailure = () => api.Networks[1].IsEnabled = false;
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => SelectAllAndSaveAsync(editor) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal(
            ("Public Net", new JsonLocalizer().Translate("errors.networkUnavailable", "en"), false),
            (string.Join(",", dialogs.LastEditor!.Networks.Select(network => network.Name)), dialogs.LastEditor.ErrorMessage,
                dialogs.LastEditor.IsSaved));
    }

    [Fact]
    public async Task LosingTheRoleWhileIssuingReloadsTheScreenWithoutCommands()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.Failures["issue-registration-code"] = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
        api.OnFailure = () => api.IsAdministrator = false;
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.IssueCodeCommand.ExecuteAsync();

        Assert.Equal(
            (false, new JsonLocalizer().TranslateApiError("errors.forbidden", "en")),
            (screen.CanWrite, screen.StatusMessage));
    }

    [Fact]
    public async Task EditingNetworksStartsWithTheDeviceNetworksSelected()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[1]);
        var dialogs = new FakeDeviceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal(
            [("Public Net", false), ("Alpha Group", true)],
            dialogs.LastEditor!.Networks.Select(network => (network.Name, network.IsSelected)));
    }

    [Fact]
    public async Task EditingNetworksNamesTheDevice()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[1]);
        var dialogs = new FakeDeviceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal("Device: Lab terminal", dialogs.LastEditor!.DeviceText);
    }

    [Fact]
    public async Task SavingNetworksSendsTheVersionAndTheSelection()
    {
        var api = FakeDeviceApi.WithNetworks();
        var device = api.AddDevice("Lab terminal", api.Networks[1]);
        device.Version = 4;
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => SelectAllAndSaveAsync(editor) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal(
            JsonSerializer.Serialize(new { version = 4, networkIds = api.Networks.Select(network => network.Id) }),
            api.Requests.Single().Body);
    }

    [Fact]
    public async Task SavedNetworksAreShownInTheList()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[1]);
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => SelectAllAndSaveAsync(editor) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal(
            ("Public Net,Alpha Group", "Action completed."),
            (string.Join(",", screen.Devices[0].Networks.Select(network => network.Title)), screen.StatusMessage));
    }

    [Fact]
    public async Task AConcurrentChangeKeepsTheDialogOpenWithTheNewVersion()
    {
        var api = FakeDeviceApi.WithNetworks();
        var device = api.AddDevice("Lab terminal", api.Networks[1]);
        api.Failures["change-device-networks"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
        api.OnFailure = () => device.Version = 7;
        var saves = 0;
        var dialogs = new FakeDeviceDialogs
        {
            OnEditor = async editor =>
            {
                while (!editor.IsSaved && saves++ < 2)
                {
                    await editor.SaveCommand.ExecuteAsync();
                }
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal(7, JsonDocument.Parse(api.Requests[^1].Body!).RootElement.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task EditingAnUnregisteredDeviceClosesTheDialogAndReloads()
    {
        var api = FakeDeviceApi.WithNetworks();
        var device = api.AddDevice("Lab terminal", api.Networks[1]);
        api.Failures["change-device-networks"] = new ManagementApiException("errors.deviceRegistrationRemoved", HttpStatusCode.NotFound);
        api.OnFailure = () => api.Devices.Remove(device);
        var dialogs = new FakeDeviceDialogs { OnEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.Equal(
            (0, "This device was unregistered meanwhile. The list was reloaded."),
            (screen.Devices.Count, screen.StatusMessage));
    }

    [Fact]
    public async Task EditingAnUnregisteredDeviceClosesTheDialog()
    {
        var api = FakeDeviceApi.WithNetworks();
        var device = api.AddDevice("Lab terminal", api.Networks[1]);
        api.Failures["change-device-networks"] = new ManagementApiException("errors.deviceRegistrationRemoved", HttpStatusCode.NotFound);
        api.OnFailure = () => api.Devices.Remove(device);
        var closed = false;
        var dialogs = new FakeDeviceDialogs
        {
            OnEditor = editor =>
            {
                editor.CloseRequested += (_, _) => closed = true;
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].EditNetworksCommand.ExecuteAsync();

        Assert.True(closed);
    }

    [Fact]
    public async Task UnregisteringAsksFirstNamingTheDevice()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0]);
        var dialogs = new FakeDeviceDialogs { ConfirmResult = false };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.Devices[0].UnregisterCommand.ExecuteAsync();

        Assert.Equal(
            ("Unregister Lab terminal? It cannot open any network until it registers again with a new code.", 0),
            (dialogs.Confirmations.Single().Message, api.Requests.Count));
    }

    [Fact]
    public async Task UnregisteringRemovesTheDevice()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0]);
        var screen = await LoadedScreenAsync(api, new FakeDeviceDialogs());

        await screen.Devices[0].UnregisterCommand.ExecuteAsync();

        Assert.Equal((0, "Action completed."), (screen.Devices.Count, screen.StatusMessage));
    }

    [Fact]
    public async Task UnregisteringADeviceAlreadyGoneReloadsTheList()
    {
        var api = FakeDeviceApi.WithNetworks();
        var device = api.AddDevice("Lab terminal", api.Networks[0]);
        api.Failures["unregister-device"] = new ManagementApiException("errors.deviceRegistrationRemoved", HttpStatusCode.NotFound);
        api.OnFailure = () => api.Devices.Remove(device);
        var screen = await LoadedScreenAsync(api, new FakeDeviceDialogs());

        await screen.Devices[0].UnregisterCommand.ExecuteAsync();

        Assert.Equal(
            (0, "This device was unregistered meanwhile. The list was reloaded."),
            (screen.Devices.Count, screen.StatusMessage));
    }

    [Fact]
    public async Task CancellingACodeRemovesIt()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddCode(api.Networks[0]);
        var screen = await LoadedScreenAsync(api, new FakeDeviceDialogs());

        await screen.Codes[0].CancelCommand.ExecuteAsync();

        Assert.Equal((0, "Action completed."), (screen.Codes.Count, screen.StatusMessage));
    }

    [Fact]
    public async Task CancellingACodeJustUsedSaysSoAndReloads()
    {
        var api = FakeDeviceApi.WithNetworks();
        var code = api.AddCode(api.Networks[0]);
        api.Failures["cancel-registration-code"] = new ManagementApiException("errors.registrationCodeUsed", HttpStatusCode.Conflict);
        api.OnFailure = () => api.Codes.Remove(code);
        var screen = await LoadedScreenAsync(api, new FakeDeviceDialogs());

        await screen.Codes[0].CancelCommand.ExecuteAsync();

        Assert.Equal(
            (0, new JsonLocalizer().Translate("errors.registrationCodeUsed", "en")),
            (screen.Codes.Count, screen.StatusMessage));
    }

    private static async Task SelectAllAndSaveAsync(DeviceNetworksEditorViewModel editor)
    {
        foreach (var network in editor.Networks)
        {
            network.IsSelected = true;
        }

        await editor.SaveCommand.ExecuteAsync();
    }

    private static async Task<DeviceScreenViewModel> LoadedScreenAsync(FakeDeviceApi api, FakeDeviceDialogs dialogs)
    {
        var screen = CreateScreen(api, dialogs);
        await screen.LoadAsync();
        return screen;
    }

    private static DeviceScreenViewModel CreateScreen(FakeDeviceApi api, FakeDeviceDialogs? dialogs = null, string locale = "en") =>
        new(api, new JsonLocalizer(), dialogs ?? new FakeDeviceDialogs(), "http://localhost:5000/api", locale, FakeDeviceApi.DevicesHref);
}
