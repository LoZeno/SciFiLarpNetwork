using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.HackingPlugs;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>
/// The hacking plugs: a list with the actions the API offers for the selected plug, and the use history of that plug.
/// The code of a plug is shown once, right after it is made or regenerated.
/// </summary>
public sealed class HackingPlugScreenViewModel : ScreenViewModel
{
    private readonly IHackingPlugDialogService _dialogs;
    private readonly string _plugsHref;
    private readonly AsyncCommand _loadUsesCommand;
    private SirenEntity? _collection;
    private SirenEntity? _usesPage;
    private HackingPlugListItem? _selectedPlug;
    private bool _showArchived;
    private string? _usesFailure;
    private int _plugsGeneration;
    private int _usesGeneration;

    public HackingPlugScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IHackingPlugDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string plugsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _plugsHref = plugsHref;
        ReloadCommand = Command(LoadPlugsAsync, () => true);
        _loadUsesCommand = Command(LoadSelectedUsesAsync, () => SelectedPlug is not null);
        NewCommand = Command(CreateAsync, () => CanWrite && !IsBusy);
        EditCommand = Command(EditAsync, () => CanActOnSelected("update-hacking-plug"));
        RegenerateCodeCommand = Command(RegenerateCodeAsync, () => CanActOnSelected("regenerate-hacking-plug-code"));
        ToggleArchivedCommand = Command(ToggleArchivedAsync, () => CanActOnSelected(ToggleArchivedAction));
        PreviousUsesCommand = UsesPageCommand(SirenRelations.Previous);
        NextUsesCommand = UsesPageCommand(SirenRelations.Next);
    }

    /// <summary>Loads the plugs again, for the uses spent meanwhile.</summary>
    public AsyncCommand ReloadCommand { get; }

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    public AsyncCommand RegenerateCodeCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public AsyncCommand PreviousUsesCommand { get; }

    public AsyncCommand NextUsesCommand { get; }

    public ObservableCollection<HackingPlugListItem> Plugs { get; } = [];

    /// <summary>The shown page of the selected plug's history, the newest use first.</summary>
    public ObservableCollection<HackingPlugUseListItem> Uses { get; } = [];

    public HackingPlugListItem? SelectedPlug
    {
        get => _selectedPlug;
        set
        {
            if (_selectedPlug == value)
            {
                return;
            }

            _selectedPlug = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleArchivedLabel));
            ShowUses(null);
            NotifyCommandsChanged();
            _loadUsesCommand.Execute(null);
        }
    }

    public bool ShowArchived
    {
        get => _showArchived;
        set
        {
            if (_showArchived == value)
            {
                return;
            }

            _showArchived = value;
            OnPropertyChanged();
            ReloadCommand.Execute(null);
        }
    }

    public string UsesPageText { get; private set; } = string.Empty;

    public bool HasUses => Uses.Count > 0;

    public string? Placeholder => IsLoaded && Plugs.Count == 0 ? Translate("hackingPlugs.none") : null;

    public bool HasPlaceholder => Placeholder is not null;

    public string? UsesPlaceholder => SelectedPlug is null ? Translate("hackingPlugs.selectPlug")
        : _usesFailure is not null ? _usesFailure
        : _usesPage is not null && Uses.Count == 0 ? Translate("hackingPlugs.usesEmpty")
        : null;

    public bool HasUsesPlaceholder => UsesPlaceholder is not null;

    public string Heading => Translate("api.hackingPlugs");

    public string NameLabel => Translate("hackingPlugs.name");

    public string KindLabel => Translate("hackingPlugs.kind");

    public string PowerLabel => Translate("hackingPlugs.power");

    public string UsageModeLabel => Translate("hackingPlugs.usageMode");

    public string RemainingUsesLabel => Translate("hackingPlugs.remainingUses");

    public string ShowArchivedLabel => Translate("skills.showArchived");

    public string ReloadLabel => Translate("common.reload");

    public string NewLabel => Translate("hackingPlugs.new");

    public string EditLabel => Translate("skills.edit");

    public string RegenerateCodeLabel => Translate("api.regenerateHackingPlugCode");

    public string ToggleArchivedLabel => Translate(SelectedPlug is { Plug.IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string UsesHeading => Translate("hackingPlugs.uses");

    public string UsedAtLabel => Translate("hackingPlugs.usedAt");

    public string CharacterLabel => Translate("hackingPlugs.character");

    public string TargetLabel => Translate("hackingPlugs.target");

    public string ChallengeLabel => Translate("hackingPlugs.challenge");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    private string ToggleArchivedAction => SelectedPlug is { Plug.IsArchived: true } ? "unarchive-hacking-plug" : "archive-hacking-plug";

    public override Task LoadAsync() => RunAsync(LoadPlugsAsync);

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(Heading), nameof(NameLabel), nameof(KindLabel), nameof(PowerLabel), nameof(UsageModeLabel),
                     nameof(RemainingUsesLabel), nameof(ShowArchivedLabel), nameof(ReloadLabel), nameof(NewLabel), nameof(EditLabel),
                     nameof(RegenerateCodeLabel), nameof(ToggleArchivedLabel), nameof(UsesHeading), nameof(UsedAtLabel),
                     nameof(CharacterLabel), nameof(TargetLabel), nameof(ChallengeLabel), nameof(PreviousLabel), nameof(NextLabel),
                     nameof(UsesPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        ReloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     NewCommand, EditCommand, RegenerateCodeCommand, ToggleArchivedCommand, PreviousUsesCommand, NextUsesCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private AsyncCommand Command(Func<Task> operation, Func<bool> canExecute) =>
        new(() => RunAsync(operation), HandleUnexpectedFailure, canExecute);

    private AsyncCommand UsesPageCommand(string relation) =>
        Command(() => LoadUsesAsync(_usesPage?.FindLinkHref(relation)),
            () => !IsBusy && _usesPage?.FindLinkHref(relation) is not null);

    private bool CanActOnSelected(string actionName) => !IsBusy && SelectedPlug?.Resource.FindAction(actionName) is not null;

    /// <summary>Loads the plugs. Only the newest load is shown, so a slow answer never contradicts the archived switch.</summary>
    private async Task LoadPlugsAsync()
    {
        var generation = ++_plugsGeneration;
        var collection = await GetAsync(_plugsHref);
        if (ShowArchived)
        {
            collection = await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        }

        if (generation != _plugsGeneration)
        {
            return;
        }

        _collection = collection;
        IsLoaded = true;
        CanWrite = collection.FindAction("create-hacking-plug") is not null;
        var selectedId = SelectedPlug?.Plug.PlugId;
        ReplaceAll(Plugs, (collection.Entities ?? []).Select(ToListItem));
        SelectedPlug = Plugs.FirstOrDefault(item => item.Plug.PlugId == selectedId);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
        NotifyCommandsChanged();
    }

    /// <summary>
    /// Loads the history of a plug that was just selected. A failure is shown in place of the history, because the
    /// status message may still tell what happened to the code of the plug.
    /// </summary>
    private async Task LoadSelectedUsesAsync()
    {
        var plug = SelectedPlug;
        try
        {
            await LoadUsesAsync(plug?.Resource.FindLinkHref(SirenRelations.HackingPlugUses));
        }
        catch (Exception failure) when (IsExpectedFailure(failure)
                                        && failure is not ManagementApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            if (ReferenceEquals(plug, SelectedPlug))
            {
                _usesFailure = Report(failure);
                OnPropertyChanged(nameof(UsesPlaceholder));
                OnPropertyChanged(nameof(HasUsesPlaceholder));
            }
        }
    }

    /// <summary>Loads a page of the history. Only the newest load is shown, so a slow answer never shows another plug's uses.</summary>
    private async Task LoadUsesAsync(string? href)
    {
        var generation = ++_usesGeneration;
        var page = await GetAsync(href ?? throw MissingAction());
        if (generation == _usesGeneration)
        {
            ShowUses(page);
        }
    }

    private void ShowUses(SirenEntity? page)
    {
        if (page is null)
        {
            _usesGeneration++;
        }

        _usesFailure = null;
        _usesPage = page;
        ReplaceAll(Uses, (page?.Entities ?? []).Select(ToUseListItem));
        UsesPageText = page is null ? string.Empty : PageText(SirenProperties.Read<HackingPlugUsesProperties>(page.Properties));
        OnPropertyChanged(nameof(UsesPageText));
        OnPropertyChanged(nameof(HasUses));
        OnPropertyChanged(nameof(UsesPlaceholder));
        OnPropertyChanged(nameof(HasUsesPlaceholder));
        NotifyCommandsChanged();
    }

    private string PageText(HackingPlugUsesProperties page) =>
        string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);

    /// <summary>
    /// Creates a plug. Every save of one dialog sends the same identifier, so saving again after a lost answer never
    /// makes a second plug.
    /// </summary>
    private async Task CreateAsync()
    {
        var action = _collection?.FindAction("create-hacking-plug") ?? throw MissingAction();
        var plugId = Guid.NewGuid();
        var submission = new Submission();
        var editor = new HackingPlugEditorViewModel(Localizer, Locale, "hackingPlugs.new",
            editor => submission.Save = SubmitEditorAsync(
                editor, () => SendAsync(submission, action, editor.CreateBody(plugId)), null));
        await ShowEditorAsync(editor, submission, ShowCodeAndReloadAsync, "hackingPlugs.createUnanswered");
    }

    /// <summary>
    /// Shows the editor, then tells how its last save ended. The window can be closed during a save, so the save is
    /// awaited here too.
    /// </summary>
    /// <param name="unansweredKey">The text for a save whose answer was lost, so it may have been done.</param>
    private async Task ShowEditorAsync(
        HackingPlugEditorViewModel editor, Submission submission, Func<SirenEntity, Task> showSaved, string unansweredKey)
    {
        await _dialogs.ShowEditorAsync(editor);
        if (submission.Save is not { } save)
        {
            return;
        }

        var isClosedEarly = !save.IsCompleted;
        await save;
        if (submission.Answer is { } answer)
        {
            await showSaved(answer);
        }
        else if (submission.MayBeDone)
        {
            await ReloadAsync(string.Format(CultureInfo.CurrentCulture, Translate(unansweredKey), editor.Name.Trim()));
        }
        else if (isClosedEarly)
        {
            StatusMessage = editor.ErrorMessage;
        }
    }

    private async Task SendAsync(Submission submission, SirenAction action, JsonElement body)
    {
        try
        {
            submission.Answer = await SubmitAsync(action, body);
        }
        catch (Exception failure) when (IsUnanswered(failure))
        {
            submission.MayBeDone = true;
            throw;
        }
    }

    /// <summary>Whether the server may have done what was asked, although no usable answer came back.</summary>
    private static bool IsUnanswered(Exception failure) =>
        failure is HttpRequestException or TaskCanceledException or JsonException
            or ManagementApiException { StatusCode: >= HttpStatusCode.InternalServerError };

    private async Task EditAsync()
    {
        var href = SelectedPlug?.Resource.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var action = resource.FindAction("update-hacking-plug") ?? throw MissingAction();
        var plug = SirenProperties.Read<HackingPlugProperties>(resource.Properties);
        var submission = new Submission();
        var editor = new HackingPlugEditorViewModel(Localizer, Locale, "hackingPlugs.edit",
            editor => submission.Save = SubmitEditorAsync(
                editor,
                () => SendAsync(submission, action, editor.CreateUpdateBody(plug.Version)),
                async () =>
                {
                    plug = SirenProperties.Read<HackingPlugProperties>((await GetAsync(href)).Properties);
                    editor.Show(plug);
                }));
        editor.Show(plug);
        await ShowEditorAsync(editor, submission, _ => ReloadAsync(Translate("actions.completed")), "hackingPlugs.editUnanswered");
    }

    /// <summary>Makes a new code. When its answer is lost, the old code may be dead already, so the message says so.</summary>
    private async Task RegenerateCodeAsync()
    {
        var item = SelectedPlug ?? throw MissingAction();
        if (!await ConfirmAsync("hackingPlugs.confirmRegenerate", item, RegenerateCodeLabel))
        {
            return;
        }

        var resource = await GetAsync(item.Resource.Href ?? throw MissingAction());
        var version = SirenProperties.Read<HackingPlugProperties>(resource.Properties).Version;
        var action = resource.FindAction("regenerate-hacking-plug-code") ?? throw MissingAction();
        SirenEntity answer;
        try
        {
            answer = await SubmitAsync(action, JsonSerializer.SerializeToElement(new { version }));
        }
        catch (Exception failure) when (IsUnanswered(failure))
        {
            await ReloadAsync(string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.codeUnanswered"), item.Plug.Name));
            return;
        }

        await ShowCodeAndReloadAsync(answer);
    }

    private async Task ToggleArchivedAsync()
    {
        var item = SelectedPlug ?? throw MissingAction();
        var action = item.Resource.FindAction(ToggleArchivedAction) ?? throw MissingAction();
        if (await ConfirmAsync(item.Plug.IsArchived ? "hackingPlugs.confirmUnarchive" : "hackingPlugs.confirmArchive", item,
                ToggleArchivedLabel))
        {
            await SubmitAsync(action, null);
            await ReloadAsync(Translate("actions.completed"));
        }
    }

    private Task<bool> ConfirmAsync(string questionKey, HackingPlugListItem item, string confirmLabel) =>
        _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate(questionKey), item.Plug.Name),
            confirmLabel,
            Translate("common.cancel")));

    /// <summary>Shows the code before anything that can fail, because it can never be read again.</summary>
    private async Task ShowCodeAndReloadAsync(SirenEntity response)
    {
        var saved = SirenProperties.Read<HackingPlugCodeProperties>(response.Properties);
        if (saved.Code is { } code)
        {
            await _dialogs.ShowCodeAsync(new HackingPlugCodeViewModel(Localizer, Locale, saved.Plug.Name, code, _dialogs.CopyAsync));
        }

        await ReloadAsync(saved.Code is null
            ? string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.codeNotShown"), saved.Plug.Name)
            : Translate("actions.completed"));
    }

    private async Task ReloadAsync(string result)
    {
        await ReportAndReloadAsync(result, LoadPlugsAsync, "workbenchProducts.notReloaded");

        // Selecting the plug again starts to load its history, which clears the message.
        StatusMessage ??= result;
    }

    private HackingPlugListItem ToListItem(SirenSubEntity resource)
    {
        var plug = SirenProperties.Read<HackingPlugProperties>(resource.Properties);
        var isGuarantee = plug.Kind == HackingPlugProperties.Guarantee;
        return new HackingPlugListItem(
            resource,
            plug,
            plug.IsArchived ? $"{plug.Name} {Translate("hackingPlugs.archivedTag")}" : plug.Name,
            Translate($"hackingPlugs.{plug.Kind}"),
            isGuarantee
                ? string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.guaranteePower"), plug.Level)
                : string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.boostPower"),
                    plug.BoostLevels?.ToString("0.##", CultureInfo.CurrentCulture), plug.CeilingDifficulty),
            Translate($"hackingPlugs.{plug.UsageMode}"),
            plug.RemainingUses?.ToString(CultureInfo.CurrentCulture) ?? Translate("hackingPlugs.unlimited"));
    }

    private HackingPlugUseListItem ToUseListItem(SirenSubEntity resource)
    {
        var use = SirenProperties.Read<HackingPlugUseProperties>(resource.Properties);
        return new HackingPlugUseListItem(
            use.UsedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            use.CharacterName,
            Translate($"hackingPlugs.target.{use.Target}"),
            Translate($"hackingPlugs.{use.Kind}"),
            use.ChallengeId.ToString("D"));
    }

    /// <summary>How far the saves of one editor came.</summary>
    private sealed class Submission
    {
        /// <summary>The latest save, which may still run after the dialog was closed.</summary>
        public Task<bool>? Save { get; set; }

        /// <summary>Whether the answer to a save was lost, so the server may have done it.</summary>
        public bool MayBeDone { get; set; }

        public SirenEntity? Answer { get; set; }
    }
}
