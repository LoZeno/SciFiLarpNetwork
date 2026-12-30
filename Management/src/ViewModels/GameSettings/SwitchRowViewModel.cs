using System.Globalization;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>A setting that is on or off.</summary>
public sealed class SwitchRowViewModel : ObservableViewModel, IGameSettingRow
{
    private readonly Func<string, string> _translate;
    private readonly bool _saved;
    private readonly bool _default;
    private bool _isOn;

    internal SwitchRowViewModel(string name, bool saved, bool defaultValue, Func<string, string> translate)
    {
        Name = name;
        _saved = saved;
        _default = defaultValue;
        _translate = translate;
        _isOn = saved;
    }

    public string Name { get; }

    public string Label => _translate($"gameSettings.{Name}");

    public string? Hint => GameSettingHints.Find(Name, _translate);

    public string DefaultText =>
        string.Format(CultureInfo.CurrentCulture, _translate("gameSettings.default"),
            _translate(_default ? "gameSettings.on" : "gameSettings.off"));

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn == value)
            {
                return;
            }

            _isOn = value;
            OnPropertyChanged();
        }
    }

    public object? Value => IsOn;

    public bool IsChanged => IsOn != _saved;

    public void Relabel()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(DefaultText));
    }
}
