using System.Globalization;
using SciFiLarpNetwork.Management.Api.GameSettings;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>A whole number, checked as the user types with the same limits the API enforces.</summary>
public sealed class NumberRowViewModel : ObservableViewModel, IGameSettingRow
{
    private readonly NumberLimits _limits;
    private readonly string _errorKey;
    private readonly Func<string, string> _translate;
    private readonly int _saved;
    private readonly int _default;
    private string _text;

    /// <param name="errorKey">The text for a number outside the limits; it may name them as {0} and {1}.</param>
    internal NumberRowViewModel(
        string name,
        int saved,
        int defaultValue,
        NumberLimits limits,
        string errorKey,
        Func<string, string> translate)
    {
        Name = name;
        _saved = saved;
        _default = defaultValue;
        _limits = limits;
        _errorKey = errorKey;
        _translate = translate;
        _text = Format(saved);
    }

    public string Name { get; }

    public string Label => _translate($"gameSettings.{Name}");

    public string? Hint => GameSettingHints.Find(Name, _translate);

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
            OnPropertyChanged(nameof(HelpText));
        }
    }

    public object? Value => Number;

    public bool IsChanged => Number != _saved;

    public string? Error => HasError
        ? string.Format(CultureInfo.CurrentCulture, _translate(_errorKey), _limits.Minimum, _limits.Maximum)
        : null;

    public bool HasError => Number is null;

    /// <summary>What a screen reader says about the text box.</summary>
    public string? HelpText => Error ?? Hint;

    private int? Number =>
        int.TryParse(Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && _limits.Allow(number)
            ? number
            : null;

    public void Relabel()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(DefaultText));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HelpText));
    }

    private static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);
}
