using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>
/// The game settings screen (SPEC-55, SPEC-26): the sections the API lists, each saved, discarded and restored on its own after
/// a confirmation. Readers see the values and change nothing. The screen has one status line for every section.
/// </summary>
public sealed class GameSettingsScreenViewModel : ScreenViewModel
{
    private const string StaleVersionCode = "errors.staleVersion";
    private readonly IGameSettingsDialogService _dialogs;
    private readonly string _settingsHref;
    private readonly AsyncCommand _reloadCommand;

    public GameSettingsScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IGameSettingsDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string settingsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _settingsHref = settingsHref;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
    }

    /// <summary>The sections, in the order the API lists them.</summary>
    public ObservableCollection<GameSettingsSectionViewModel> Sections { get; } = [];

    public string Heading => Translate("api.gameSettings");

    public string SaveLabel => Translate("common.save");

    public string DiscardLabel => Translate("gameSettings.discard");

    public string RestoreDefaultsLabel => Translate("gameSettings.restoreDefaults");

    public override Task LoadAsync() => RunAsync(LoadSectionsAsync);

    internal Task SaveAsync(GameSettingsSectionViewModel section) =>
        RunAsync(() => SaveSectionAsync(section, section.EditedBody(), "gameSettings.confirmSave", SaveLabel, "gameSettings.saved"));

    internal Task RestoreDefaultsAsync(GameSettingsSectionViewModel section) =>
        RunAsync(() => SaveSectionAsync(
            section, section.DefaultsBody(), "gameSettings.confirmRestore", RestoreDefaultsLabel, "gameSettings.restored"));

    /// <summary>Asks for a preview. It never makes the screen busy, so the user can go on typing.</summary>
    /// <returns>The preview, or why there is none.</returns>
    internal async Task<(SirenEntity? Preview, string? Failure)> PreviewAsync(SirenAction action, JsonElement values)
    {
        try
        {
            return (await SubmitAsync(action, values), null);
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            return (null, Report(failure));
        }
    }

    internal string TranslateText(string key) => Translate(key);

    internal void ReportUnexpectedFailure(Exception exception) => HandleUnexpectedFailure(exception);

    private protected override void OnLocaleChanged()
    {
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(SaveLabel));
        OnPropertyChanged(nameof(DiscardLabel));
        OnPropertyChanged(nameof(RestoreDefaultsLabel));
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var section in Sections)
        {
            section.NotifyCommandsChanged();
        }
    }

    private async Task LoadSectionsAsync()
    {
        // The screen is reloaded on every visit, and a failed reload must be offered again like a failed first load.
        IsLoaded = false;
        var settings = await GetAsync(_settingsHref);
        var hrefs = (settings.Entities ?? []).Select(entity => entity.Href ?? throw MissingAction()).ToList();
        if (hrefs.Count == 0)
        {
            throw MissingAction();
        }

        if (!hrefs.SequenceEqual(Sections.Select(section => section.Href), StringComparer.Ordinal))
        {
            ReplaceAll(Sections, hrefs.Select(href => new GameSettingsSectionViewModel(this, href)));
        }

        foreach (var section in Sections)
        {
            section.Relabel(await GetAsync(section.Href));
        }

        IsLoaded = true;
        CanWrite = Sections.Any(section => section.Save is not null);
    }

    private async Task SaveSectionAsync(
        GameSettingsSectionViewModel section,
        JsonElement body,
        string questionKey,
        string confirmLabel,
        string doneKey)
    {
        var action = section.Save ?? throw MissingAction();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"), About(questionKey, section), confirmLabel, Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        try
        {
            section.Show(await SubmitAsync(action, body));
            StatusMessage = About(doneKey, section);
        }
        catch (ManagementApiException failure) when (failure.ErrorCode == StaleVersionCode)
        {
            section.Show(await GetAsync(section.Href));
            StatusMessage = About("gameSettings.changedByOthers", section);
        }
    }

    private string About(string key, GameSettingsSectionViewModel section) =>
        string.Format(CultureInfo.CurrentCulture, Translate(key), section.Title);
}
