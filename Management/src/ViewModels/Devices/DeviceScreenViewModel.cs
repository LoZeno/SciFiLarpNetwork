using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Devices;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>
/// The registered devices screen: every registered device with its networks, and the unused registration codes.
/// Administrators issue codes, cancel unused ones, change a device's networks and unregister a device; readers see the
/// lists only. The server still authorizes and validates every change.
/// </summary>
public sealed class DeviceScreenViewModel : ScreenViewModel
{
    private const string IssueCodeAction = "issue-registration-code";
    private const string ConcurrentChangeCode = "errors.concurrentChange";
    private const string NetworkUnavailableCode = "errors.networkUnavailable";
    private readonly IDeviceDialogService _dialogs;
    private readonly string _devicesHref;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _codes;
    private DeviceNetworkChoices _choices = new([], null);
    private int _loadGeneration;

    public DeviceScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IDeviceDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string devicesHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _devicesHref = devicesHref;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        IssueCodeCommand = new AsyncCommand(() => RunAsync(IssueCodeAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
    }

    public AsyncCommand IssueCodeCommand { get; }

    public ObservableCollection<DeviceRowViewModel> Devices { get; } = [];

    public ObservableCollection<RegistrationCodeRowViewModel> Codes { get; } = [];

    public string DevicesHeading => Translate("devices.heading");

    public string CodesHeading => Translate("devices.codes");

    public string NameHeader => Translate("devices.name");

    public string NetworksHeader => Translate("devices.networks");

    public string RegisteredAtHeader => Translate("devices.registeredAt");

    public string RegisteredByHeader => Translate("devices.registeredBy");

    public string IssuedByHeader => Translate("devices.issuedBy");

    public string ExpiresAtHeader => Translate("devices.expiresAt");

    public string IssueCodeLabel => Translate("devices.issueCode");

    public string EditNetworksLabel => Translate("devices.editNetworks");

    public string UnregisterLabel => Translate("devices.unregister");

    public string CancelCodeLabel => Translate("devices.cancelCode");

    public string? DevicesPlaceholder => IsLoaded && Devices.Count == 0 ? Translate("devices.noDevices") : null;

    public bool HasDevicesPlaceholder => DevicesPlaceholder is not null;

    public string? CodesPlaceholder => IsLoaded && Codes.Count == 0 ? Translate("devices.noCodes") : null;

    public bool HasCodesPlaceholder => CodesPlaceholder is not null;

    public override Task LoadAsync() => RunAsync(LoadCoreAsync);

    internal bool CanRun(SirenAction? action) => action is not null && !IsBusy;

    internal void ReportUnexpectedFailure(Exception exception) => HandleUnexpectedFailure(exception);

    internal Task EditNetworksAsync(DeviceRowViewModel device) => RunAsync(() => EditNetworksCoreAsync(device));

    internal Task UnregisterAsync(DeviceRowViewModel device) => RunAsync(() => UnregisterCoreAsync(device));

    internal Task CancelCodeAsync(RegistrationCodeRowViewModel code) => RunAsync(() => CancelCodeCoreAsync(code));

    private protected override void OnLocaleChanged()
    {
        OnPropertyChanged(nameof(DevicesHeading));
        OnPropertyChanged(nameof(CodesHeading));
        OnPropertyChanged(nameof(NameHeader));
        OnPropertyChanged(nameof(NetworksHeader));
        OnPropertyChanged(nameof(RegisteredAtHeader));
        OnPropertyChanged(nameof(RegisteredByHeader));
        OnPropertyChanged(nameof(IssuedByHeader));
        OnPropertyChanged(nameof(ExpiresAtHeader));
        OnPropertyChanged(nameof(IssueCodeLabel));
        OnPropertyChanged(nameof(EditNetworksLabel));
        OnPropertyChanged(nameof(UnregisterLabel));
        OnPropertyChanged(nameof(CancelCodeLabel));
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        IssueCodeCommand.NotifyCanExecuteChanged();
        foreach (var device in Devices)
        {
            device.NotifyCommandsChanged();
        }

        foreach (var code in Codes)
        {
            code.NotifyCommandsChanged();
        }
    }

    private async Task LoadCoreAsync()
    {
        var generation = ++_loadGeneration;
        var devices = await GetAsync(_devicesHref);
        var codes = await GetAsync(devices.FindLinkHref(SirenRelations.RegistrationCodes) ?? throw MissingAction());
        if (generation != _loadGeneration)
        {
            return;
        }

        var collection = SirenProperties.Read<DeviceCollectionProperties>(devices.Properties);
        _choices = new DeviceNetworkChoices(collection.NetworkChoices, collection.DefaultNetworkName);
        _codes = codes;
        IsLoaded = true;
        CanWrite = codes.FindAction(IssueCodeAction) is not null;
        ReplaceAll(Devices, (devices.Entities ?? []).Select(ToDeviceRow));
        ReplaceAll(Codes, (codes.Entities ?? []).Select(ToCodeRow));
        NotifyListsChanged();
    }

    private async Task IssueCodeAsync()
    {
        var action = _codes?.FindAction(IssueCodeAction) ?? throw MissingAction();
        var issued = new StrongBox<IssuedRegistrationCodeProperties?>();
        string? closingMessage = null;
        var editor = new DeviceNetworksEditorViewModel(
            Localizer,
            Locale,
            DeviceNetworksEditorKind.IssueCode,
            null,
            _choices,
            _choices.Networks.Where(network => network.IsDefault).Select(network => network.NetworkId),
            async editor =>
            {
                try
                {
                    var entity = await SubmitAsync(action, NetworksBody(editor));
                    issued.Value = SirenProperties.Read<IssuedRegistrationCodeProperties>(entity.Properties);
                    return DeviceEditorOutcome.Saved;
                }
                catch (Exception failure) when (IsExpectedFailure(failure))
                {
                    return CloseWith(await ReportInEditorAsync(editor, failure), editor, ref closingMessage);
                }
            });
        await _dialogs.ShowNetworksEditorAsync(editor);
        if (issued.Value is not { } code)
        {
            await ReloadAfterClosingAsync(closingMessage);
            return;
        }

        // The server keeps only the code's hash, so the code is shown before anything else can fail.
        await _dialogs.ShowIssuedCodeAsync(new IssuedRegistrationCodeViewModel(
            Localizer,
            Locale,
            code.Code,
            code.ExpiresAtUtc,
            Tags(code.Networks),
            _dialogs.CopyAsync));
        await LoadCoreAsync();
    }

    private async Task EditNetworksCoreAsync(DeviceRowViewModel device)
    {
        var action = device.Entity.FindAction(DeviceRowViewModel.ChangeNetworksAction) ?? throw MissingAction();
        string? closingMessage = null;
        var editor = new DeviceNetworksEditorViewModel(
            Localizer,
            Locale,
            DeviceNetworksEditorKind.EditDevice,
            device.Name,
            _choices,
            device.NetworkIds,
            async editor =>
            {
                try
                {
                    await ApiClient.ExecuteActionAsync(ApiBaseUrl, action, NetworksBody(editor), Locale);
                    return DeviceEditorOutcome.Saved;
                }
                catch (ManagementApiException failure) when (failure.StatusCode == HttpStatusCode.NotFound)
                {
                    closingMessage = Translate("devices.deviceGone");
                    return DeviceEditorOutcome.Closed;
                }
                catch (ManagementApiException failure) when (failure.ErrorCode == ConcurrentChangeCode)
                {
                    var latest = await FindDeviceAsync(device.Entity);
                    if (latest is null)
                    {
                        closingMessage = Translate("devices.deviceGone");
                        return DeviceEditorOutcome.Closed;
                    }

                    editor.Version = latest.Version;
                    action = latest.Entity.FindAction(DeviceRowViewModel.ChangeNetworksAction) ?? throw MissingAction();
                    editor.ErrorMessage = Report(failure);
                    return DeviceEditorOutcome.Failed;
                }
                catch (Exception failure) when (IsExpectedFailure(failure))
                {
                    return CloseWith(await ReportInEditorAsync(editor, failure), editor, ref closingMessage);
                }
            })
        {
            Version = device.Version
        };
        await _dialogs.ShowNetworksEditorAsync(editor);
        await ReloadAfterClosingAsync(editor.IsSaved ? Translate("actions.completed") : closingMessage);
    }

    /// <summary>Notes the dialog's error when the dialog closes on it, so the screen shows it after reloading.</summary>
    private static DeviceEditorOutcome CloseWith(
        DeviceEditorOutcome outcome,
        DeviceNetworksEditorViewModel editor,
        ref string? closingMessage)
    {
        if (outcome == DeviceEditorOutcome.Closed)
        {
            closingMessage = editor.ErrorMessage;
        }

        return outcome;
    }

    /// <summary>Reloads the lists after a dialog saved or closed on a refusal, and shows <paramref name="message"/>.</summary>
    private async Task ReloadAfterClosingAsync(string? message)
    {
        if (message is null)
        {
            return;
        }

        await LoadCoreAsync();
        StatusMessage = message;
    }

    private async Task UnregisterCoreAsync(DeviceRowViewModel device)
    {
        var action = device.Entity.FindAction(DeviceRowViewModel.UnregisterAction) ?? throw MissingAction();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate("devices.confirmUnregister"), device.Name),
            Translate("devices.unregister"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        await ExecuteAndReloadAsync(action, failure =>
            failure.StatusCode == HttpStatusCode.NotFound ? Translate("devices.deviceGone") : Report(failure));
    }

    private Task CancelCodeCoreAsync(RegistrationCodeRowViewModel code) =>
        ExecuteAndReloadAsync(code.Entity.FindAction(RegistrationCodeRowViewModel.CancelAction) ?? throw MissingAction(), Report);

    /// <summary>
    /// Runs a row's change and reloads both lists. A refusal also reloads them, since it means the list is stale: the
    /// device was unregistered, the code was used or expired, or the signed-in account lost its role.
    /// </summary>
    private async Task ExecuteAndReloadAsync(SirenAction action, Func<ManagementApiException, string> describeRefusal)
    {
        try
        {
            await ApiClient.ExecuteActionAsync(ApiBaseUrl, action, Locale);
        }
        catch (ManagementApiException failure) when (failure.StatusCode != HttpStatusCode.Unauthorized)
        {
            await LoadCoreAsync();
            StatusMessage = describeRefusal(failure);
            return;
        }

        await LoadCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    /// <summary>
    /// Shows a failure in the dialog. After a network was disabled or removed, the dialog also gets the networks still
    /// offered, keeping the selection of those that remain.
    /// </summary>
    private async Task<DeviceEditorOutcome> ReportInEditorAsync(DeviceNetworksEditorViewModel editor, Exception failure)
    {
        var message = Report(failure);
        if (failure is ManagementApiException { ErrorCode: NetworkUnavailableCode })
        {
            await LoadCoreAsync();
            editor.ShowChoices(_choices, editor.SelectedNetworkIds);
        }

        editor.ErrorMessage = message;
        return failure is ManagementApiException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized }
            ? DeviceEditorOutcome.Closed
            : DeviceEditorOutcome.Failed;
    }

    private async Task<DeviceRowViewModel?> FindDeviceAsync(SirenSubEntity device)
    {
        var deviceId = SirenProperties.Read<RegisteredDeviceProperties>(device.Properties).DeviceId;
        await LoadCoreAsync();
        return Devices.FirstOrDefault(row =>
            SirenProperties.Read<RegisteredDeviceProperties>(row.Entity.Properties).DeviceId == deviceId);
    }

    private static JsonElement NetworksBody(DeviceNetworksEditorViewModel editor) =>
        editor.Kind == DeviceNetworksEditorKind.IssueCode
            ? JsonSerializer.SerializeToElement(new { networkIds = editor.SelectedNetworkIds })
            : JsonSerializer.SerializeToElement(new { version = editor.Version, networkIds = editor.SelectedNetworkIds });

    private void NotifyListsChanged()
    {
        OnPropertyChanged(nameof(DevicesPlaceholder));
        OnPropertyChanged(nameof(HasDevicesPlaceholder));
        OnPropertyChanged(nameof(CodesPlaceholder));
        OnPropertyChanged(nameof(HasCodesPlaceholder));
    }

    private DeviceRowViewModel ToDeviceRow(SirenSubEntity entity)
    {
        var device = SirenProperties.Read<RegisteredDeviceProperties>(entity.Properties);
        return new DeviceRowViewModel(
            this,
            entity,
            device.Name,
            Tags(device.Networks),
            [.. device.Networks.Select(network => network.NetworkId)],
            device.RegisteredAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            device.RegisteredBy ?? string.Empty,
            device.Version);
    }

    private RegistrationCodeRowViewModel ToCodeRow(SirenSubEntity entity)
    {
        var code = SirenProperties.Read<RegistrationCodeProperties>(entity.Properties);
        return new RegistrationCodeRowViewModel(
            this,
            entity,
            Tags(code.Networks),
            code.IssuedBy ?? string.Empty,
            code.ExpiresAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
    }

    private DeviceNetworkTag[] Tags(IEnumerable<ListedNetworkProperties> networks) =>
    [
        .. networks.Select(network => new DeviceNetworkTag(
            network.IsEnabled ? network.Name : $"{network.Name} {Translate("networks.disabledTag")}",
            NetworkThemeLooks.For(network.Theme),
            network.IsEnabled))
    ];
}
