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
    private SirenEntity? _latest;
    private GameSettingsSectionProperties? _saved;
    private long _editedVersion;

    internal GameSettingsSectionViewModel(GameSettingsScreenViewModel screen, string href)
    {
        _screen = screen;
        Href = href;
        SaveCommand = new AsyncCommand(() => screen.SaveAsync(this), screen.ReportUnexpectedFailure,
            () => CanEdit && Rows.Any(row => row.IsChanged) && Rows.All(row => row.Value is not null));
        RestoreDefaultsCommand = new AsyncCommand(() => screen.RestoreDefaultsAsync(this), screen.ReportUnexpectedFailure,
            () => CanEdit && !HasDefaults);
        DiscardCommand = new AsyncCommand(DiscardAsync, screen.ReportUnexpectedFailure,
            () => CanEdit && (Rows.Any(row => row.IsChanged) || _saved?.Version != _editedVersion));
    }

    public string Href { get; }

    public string Title => _saved?.Title ?? string.Empty;

    public string Description => _saved?.Description ?? string.Empty;

    public ObservableCollection<IGameSettingRow> Rows { get; } = [];

    /// <summary>Whether the user may change the section now: the API offers it and nothing is running.</summary>
    public bool CanEdit => Save is not null && !_screen.IsBusy;

    public AsyncCommand SaveCommand { get; }

    public AsyncCommand RestoreDefaultsCommand { get; }

    public AsyncCommand DiscardCommand { get; }

    /// <summary>The action that saves the section, or <see langword="null"/> for a reader.</summary>
    internal SirenAction? Save { get; private set; }

    private bool HasDefaults => _saved is not { } saved || JsonElement.DeepEquals(saved.Values, saved.Defaults);

    /// <summary>Shows the saved values, dropping every edit.</summary>
    internal void Show(SirenEntity section)
    {
        _latest = section;
        _saved = SirenProperties.Read<GameSettingsSectionProperties>(section.Properties);
        _editedVersion = _saved.Version;
        Save = section.FindAction(SaveAction);
        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Rows.Clear();
        foreach (var setting in _saved.Values.EnumerateObject())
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
    /// Takes over the section as it is saved now, in the screen's language. Edits stay, and stay based on the version
    /// they were made on, so a save still notices another administrator's change; discarding them shows that change.
    /// </summary>
    internal void Relabel(SirenEntity section)
    {
        if (_saved is null || !Rows.Any(row => row.IsChanged))
        {
            Show(section);
            return;
        }

        _latest = section;
        _saved = SirenProperties.Read<GameSettingsSectionProperties>(section.Properties);
        foreach (var row in Rows)
        {
            row.Relabel();
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        NotifyCommandsChanged();
    }

    internal JsonElement EditedBody() => Body(Rows.Select(row => KeyValuePair.Create(row.Name, row.Value)));

    internal JsonElement DefaultsBody() =>
        Body(_saved!.Defaults.EnumerateObject().Select(setting => KeyValuePair.Create(setting.Name, (object?)setting.Value)));

    internal void NotifyCommandsChanged()
    {
        OnPropertyChanged(nameof(CanEdit));
        SaveCommand.NotifyCanExecuteChanged();
        RestoreDefaultsCommand.NotifyCanExecuteChanged();
        DiscardCommand.NotifyCanExecuteChanged();
    }

    private JsonElement Body(IEnumerable<KeyValuePair<string, object?>> settings) =>
        JsonSerializer.SerializeToElement(
            new Dictionary<string, object?>(settings) { ["version"] = _editedVersion });

    private IGameSettingRow CreateRow(JsonProperty setting)
    {
        var defaultValue = _saved!.Defaults.GetProperty(setting.Name);
        return setting.Value.ValueKind == JsonValueKind.Number
            ? new WaitTimeRowViewModel(setting.Name, setting.Value.GetInt32(), defaultValue.GetInt32(), _screen.TranslateText)
            : new SwitchRowViewModel(setting.Name, setting.Value.GetBoolean(), defaultValue.GetBoolean(), _screen.TranslateText);
    }

    private Task DiscardAsync()
    {
        Show(_latest!);
        return Task.CompletedTask;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => NotifyCommandsChanged();
}
