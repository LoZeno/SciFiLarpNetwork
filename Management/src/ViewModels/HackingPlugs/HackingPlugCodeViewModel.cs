using System.Diagnostics;
using System.Globalization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>
/// Shows the code of a new or regenerated plug, with a Copy button. This is the only time the code is shown: the server
/// keeps only its hash.
/// </summary>
public sealed class HackingPlugCodeViewModel : ObservableViewModel
{
    private readonly IManagementLocalizer _localizer;
    private readonly string _locale;
    private string? _copyStatus;

    internal HackingPlugCodeViewModel(
        IManagementLocalizer localizer,
        string locale,
        string plugName,
        string code,
        Func<string, Task> copy)
    {
        _localizer = localizer;
        _locale = locale;
        Title = string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.codeTitle"), plugName);
        Code = code;
        CopyCommand = new AsyncCommand(
            async () =>
            {
                await copy(Code);
                CopyStatus = Translate("devices.copied");
            },
            failure =>
            {
                Trace.TraceError("Copying the plug code failed: {0}", failure);
                CopyStatus = Translate("common.error");
            });
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    public string Title { get; }

    public string Intro => Translate("hackingPlugs.codeIntro");

    public string Code { get; }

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
