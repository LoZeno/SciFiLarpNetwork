using System.Diagnostics;
using System.Globalization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>
/// Shows a code just issued, large, with its expiry and a Copy button. This is the only time the code is shown: the
/// server keeps only its hash.
/// </summary>
public sealed class IssuedRegistrationCodeViewModel : ObservableViewModel
{
    private readonly IManagementLocalizer _localizer;
    private readonly string _locale;
    private string? _copyStatus;

    internal IssuedRegistrationCodeViewModel(
        IManagementLocalizer localizer,
        string locale,
        string code,
        DateTimeOffset expiresAtUtc,
        IReadOnlyList<DeviceNetworkTag> networks,
        Func<string, Task> copy)
    {
        _localizer = localizer;
        _locale = locale;
        Code = code;
        Networks = networks;
        ExpiresText = string.Format(CultureInfo.CurrentCulture, Translate("devices.expiresAtValue"),
            expiresAtUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture));
        CopyCommand = new AsyncCommand(
            async () =>
            {
                await copy(Code);
                CopyStatus = Translate("devices.copied");
            },
            failure =>
            {
                Trace.TraceError("Copying the registration code failed: {0}", failure);
                CopyStatus = Translate("common.error");
            });
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    public string Title => Translate("devices.issuedCodeTitle");

    public string Intro => Translate("devices.issuedCodeIntro");

    public string Code { get; }

    public string ExpiresText { get; }

    public IReadOnlyList<DeviceNetworkTag> Networks { get; }

    public string CopyLabel => Translate("devices.copy");

    public string CloseLabel => Translate("common.close");

    public string? CopyStatus
    {
        get => _copyStatus;
        private set
        {
            if (_copyStatus == value)
            {
                return;
            }

            _copyStatus = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasCopyStatus));
        }
    }

    public bool HasCopyStatus => CopyStatus is not null;

    public AsyncCommand CopyCommand { get; }

    public DelegateCommand CloseCommand { get; }

    private string Translate(string key) => _localizer.Translate(key, _locale);
}
