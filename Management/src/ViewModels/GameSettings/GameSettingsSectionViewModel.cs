using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.GameSettings;
using SciFiLarpNetwork.Management.Api.Skills;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>
/// One section of the game settings with its own Save, Discard changes and Restore defaults, so changing one section
/// never touches another.
/// </summary>
public sealed class GameSettingsSectionViewModel : ObservableViewModel
{
    private const string SaveAction = "save-game-settings";
    private readonly GameSettingsScreenViewModel _screen;
    private GameSettingsSectionProperties? _properties;

    internal GameSettingsSectionViewModel(GameSettingsScreenViewModel screen, string href)
    {
        _screen = screen;
        Href = href;
        SaveCommand = new AsyncCommand(() => screen.SaveAsync(this), screen.ReportUnexpectedFailure,
            () => CanEdit && Rows.Any(row => row.IsChanged) && Rows.All(row => row.Value is not null));
        RestoreDefaultsCommand = new AsyncCommand(() => screen.RestoreDefaultsAsync(this), screen.ReportUnexpectedFailure,
            () => CanEdit && !HasDefaults);
        DiscardCommand = new AsyncCommand(DiscardAsync, screen.ReportUnexpectedFailure,
            () => CanEdit && Rows.Any(row => row.IsChanged));
    }

    public string Href { get; }

    public string Title => _properties?.Title ?? string.Empty;

    public string Description => _properties?.Description ?? string.Empty;

    public ObservableCollection<IGameSettingRow> Rows { get; } = [];

    /// <summary>Whether the user may change the section now: the API offers it and nothing is running.</summary>
    public bool CanEdit => Save is not null && !_screen.IsBusy;

    public AsyncCommand SaveCommand { get; }

    public AsyncCommand RestoreDefaultsCommand { get; }

    public AsyncCommand DiscardCommand { get; }

    /// <summary>The action that saves the section, or <see langword="null"/> for a reader.</summary>
    internal SirenAction? Save { get; private set; }

    private bool HasDefaults => _properties is not { } properties || JsonElement.DeepEquals(properties.Values, properties.Defaults);

    /// <summary>Shows the saved values, dropping every edit.</summary>
    internal void Show(SirenEntity section)
    {
        _properties = SirenProperties.Read<GameSettingsSectionProperties>(section.Properties);
        Save = section.FindAction(SaveAction);
        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Rows.Clear();
        foreach (var setting in _properties.Values.EnumerateObject())
        {
            var row = CreateRow(setting);
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        NotifyCommandsChanged();
    }

    /// <summary>
    /// Shows the section in another language. Edits stay, and stay based on the version they were made on, so a save
    /// still notices another administrator's change.
    /// </summary>
    internal void Relabel(SirenEntity section)
    {
        if (_properties is not { } current || !Rows.Any(row => row.IsChanged))
        {
            Show(section);
            return;
        }

        var translated = SirenProperties.Read<GameSettingsSectionProperties>(section.Properties);
        _properties = current with { Title = translated.Title, Description = translated.Description };
        foreach (var row in Rows)
        {
            row.Relabel();
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
    }

    internal JsonElement EditedBody() => Body(Rows.Select(row => KeyValuePair.Create(row.Name, row.Value)));

    internal JsonElement DefaultsBody() =>
        Body(_properties!.Defaults.EnumerateObject().Select(setting => KeyValuePair.Create(setting.Name, (object?)setting.Value)));

    internal void NotifyCommandsChanged()
    {
        OnPropertyChanged(nameof(CanEdit));
        SaveCommand.NotifyCanExecuteChanged();
        RestoreDefaultsCommand.NotifyCanExecuteChanged();
        DiscardCommand.NotifyCanExecuteChanged();
    }

    private JsonElement Body(IEnumerable<KeyValuePair<string, object?>> settings) =>
        JsonSerializer.SerializeToElement(
            new Dictionary<string, object?>(settings) { ["version"] = _properties!.Version });

    private IGameSettingRow CreateRow(JsonProperty setting)
    {
        var defaultValue = _properties!.Defaults.GetProperty(setting.Name);
        return setting.Value.ValueKind == JsonValueKind.Number
            ? new WaitTimeRowViewModel(setting.Name, setting.Value.GetInt32(), defaultValue.GetInt32(), _screen.TranslateText)
            : new SwitchRowViewModel(setting.Name, setting.Value.GetBoolean(), defaultValue.GetBoolean(), _screen.TranslateText);
    }

    private Task DiscardAsync()
    {
        foreach (var row in Rows)
        {
            row.Discard();
        }

        return Task.CompletedTask;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => NotifyCommandsChanged();
}
