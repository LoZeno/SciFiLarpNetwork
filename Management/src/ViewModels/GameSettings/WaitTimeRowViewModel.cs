using System.Globalization;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>A wait time in whole seconds, checked as the user types with the same limits the API enforces.</summary>
public sealed class WaitTimeRowViewModel : ObservableViewModel, IGameSettingRow
{
    private const int MaximumSeconds = 600;
    private readonly Func<string, string> _translate;
    private readonly int _saved;
    private readonly int _default;
    private string _text;

    internal WaitTimeRowViewModel(string name, int saved, int defaultValue, Func<string, string> translate)
    {
        Name = name;
        _saved = saved;
        _default = defaultValue;
        _translate = translate;
        _text = Format(saved);
    }

    public string Name { get; }

    public string Label => _translate($"gameSettings.{Name}");

    public string DefaultText =>
        string.Format(CultureInfo.CurrentCulture, _translate("gameSettings.default"), Format(_default));

    public string Text
    {
        get => _text;
        set
        {
            // An emptied text box sends null.
            var text = value ?? string.Empty;
            if (_text == text)
            {
                return;
            }

            _text = text;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Error));
            OnPropertyChanged(nameof(HasError));
        }
    }

    public object? Value => Seconds;

    public bool IsChanged => Seconds != _saved;

    public string? Error => HasError ? _translate("errors.invalidWaitTime") : null;

    public bool HasError => Seconds is null;

    private int? Seconds =>
        int.TryParse(Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        && seconds <= MaximumSeconds
            ? seconds
            : null;

    public void Relabel()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(DefaultText));
        OnPropertyChanged(nameof(Error));
    }

    public void Discard() => Text = Format(_saved);

    private static string Format(int seconds) => seconds.ToString(CultureInfo.InvariantCulture);
}
