using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.HackingPlugs;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>
/// The hacking plugs: a list with the actions the API offers for the selected plug, and the use history of that plug.
/// The code of a plug is only on its printed card. While the screen is open it listens to live updates and reloads what
/// it shows.
/// </summary>
public sealed class HackingPlugScreenViewModel : ScreenViewModel, IDisposable
{
    private const string PdfMediaType = "application/pdf";
    private const int MaxPreviewCards = 200;
    private const string CardsFileName = "plug-cards.pdf";
    private const string CardsPreviewFileName = "plug-cards-preview.pdf";
    private static readonly CardPrintTexts CardTexts = new(
        Title: "hackingPlugs.printCardsTitle",
        Warning: "hackingPlugs.cardsWarning",
        ToggleAll: "hackingPlugs.toggleAll",
        NothingSelected: "errors.noPlugsSelected",
        FileLocked: "hackingPlugs.cardsFileLocked",
        NotWritten: "hackingPlugs.cardsNotWritten",
        MayHaveChanged: "hackingPlugs.cardsMayHaveChanged");
    private readonly IHackingPlugDialogService _dialogs;
    private readonly string _plugsHref;
    private readonly ScreenLiveUpdates _liveUpdates;
    private readonly AsyncCommand _loadUsesCommand;
    private readonly AsyncCommand _liveReloadCommand;
    private SirenEntity? _collection;
    private SirenEntity? _usesPage;
    private HackingPlugListItem? _selectedPlug;
    private bool _showArchived;
    private bool _isRefilling;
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
        _liveReloadCommand = new AsyncCommand(ReloadLiveAsync, HandleUnexpectedFailure);
        _liveUpdates = new ScreenLiveUpdates("messages.liveUpdatesInterrupted", "hackingPlugs.liveUpdatesUnavailable",
            NotifyLiveUpdatesNoteChanged, () => _liveReloadCommand.Execute(null));
        ReloadCommand = Command(LoadAndListenAsync, () => true);
        _loadUsesCommand = Command(LoadSelectedUsesAsync, () => SelectedPlug is not null);
        NewCommand = Command(CreateAsync, () => CanWrite && !IsBusy);
        EditCommand = Command(EditAsync, () => CanActOnSelected("update-hacking-plug"));
        PreviewCardsCommand = Command(PreviewCardsAsync, () => CanPrint("preview-hacking-plug-cards"));
        PrintCardsCommand = Command(PrintCardsAsync, () => CanPrint("print-hacking-plug-cards"));
        ToggleArchivedCommand = Command(ToggleArchivedAsync, () => CanActOnSelected(ToggleArchivedAction));
        PreviousUsesCommand = UsesPageCommand(SirenRelations.Previous);
        NextUsesCommand = UsesPageCommand(SirenRelations.Next);
    }

    /// <summary>Loads the plugs again and, when live updates are missing, tries to listen again.</summary>
    public AsyncCommand ReloadCommand { get; }

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    /// <summary>Shows the cards of the plugs in the list with a sample code; no code changes.</summary>
    public AsyncCommand PreviewCardsCommand { get; }

    public AsyncCommand PrintCardsCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public AsyncCommand PreviousUsesCommand { get; }

    public AsyncCommand NextUsesCommand { get; }

    public ObservableCollection<HackingPlugListItem> Plugs { get; } = [];

    /// <summary>The shown page of the selected plug's history, the newest use first.</summary>
    public ObservableCollection<HackingPlugUseListItem> Uses { get; } = [];

    /// <remarks>The list control clears its selection while its rows are replaced; that is not the user's choice.</remarks>
    public HackingPlugListItem? SelectedPlug
    {
        get => _selectedPlug;
        set
        {
            if (_isRefilling || _selectedPlug == value)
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

    /// <summary>Why the list may be out of date: live updates are missing or a live reload failed. It has its own line, so no action hides it.</summary>
    public string? LiveUpdatesNote => DescribeNote(_liveUpdates);

    public bool HasLiveUpdatesNote => LiveUpdatesNote is not null;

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

    public string PreviewCardsLabel => Translate("hackingPlugs.previewCards");

    public string PrintCardsLabel => Translate("hackingPlugs.printCards");

    public string ToggleArchivedLabel => Translate(SelectedPlug is { Plug.IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string UsesHeading => Translate("hackingPlugs.uses");

    public string UsedAtLabel => Translate("hackingPlugs.usedAt");

    public string CharacterLabel => Translate("hackingPlugs.character");

    public string TargetLabel => Translate("hackingPlugs.target");

    public string ChallengeLabel => Translate("hackingPlugs.challenge");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    private string ToggleArchivedAction => SelectedPlug is { Plug.IsArchived: true } ? "unarchive-hacking-plug" : "archive-hacking-plug";

    public override Task LoadAsync() => RunUserOperationAsync(LoadAndListenAsync);

    /// <summary>Stops listening to live updates.</summary>
    public void Dispose() => _liveUpdates.Dispose();

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(Heading), nameof(NameLabel), nameof(KindLabel), nameof(PowerLabel), nameof(UsageModeLabel),
                     nameof(RemainingUsesLabel), nameof(ShowArchivedLabel), nameof(ReloadLabel), nameof(NewLabel), nameof(EditLabel),
                     nameof(PreviewCardsLabel), nameof(PrintCardsLabel), nameof(ToggleArchivedLabel), nameof(UsesHeading), nameof(UsedAtLabel),
                     nameof(CharacterLabel), nameof(TargetLabel), nameof(ChallengeLabel), nameof(PreviousLabel), nameof(NextLabel),
                     nameof(UsesPlaceholder), nameof(LiveUpdatesNote)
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
                     NewCommand, EditCommand, PreviewCardsCommand, PrintCardsCommand, ToggleArchivedCommand, PreviousUsesCommand,
                     NextUsesCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private AsyncCommand Command(Func<Task> operation, Func<bool> canExecute) =>
        new(() => RunUserOperationAsync(operation), HandleUnexpectedFailure, canExecute);

    /// <summary>Runs the user's own load or action. Live reloads wait until it ends.</summary>
    private Task RunUserOperationAsync(Func<Task> operation) => _liveUpdates.HoldReloadsAsync(() => RunAsync(operation));

    private AsyncCommand UsesPageCommand(string relation) =>
        Command(() => LoadUsesAsync(_usesPage?.FindLinkHref(relation)),
            () => !IsBusy && _usesPage?.FindLinkHref(relation) is not null);

    private bool CanActOnSelected(string actionName) => !IsBusy && SelectedPlug?.Resource.FindAction(actionName) is not null;

    private bool CanPrint(string actionName) => !IsBusy && Plugs.Count > 0 && _collection?.FindAction(actionName) is not null;

    private async Task LoadAndListenAsync()
    {
        await LoadPlugsAsync();
        await _liveUpdates.StartAsync(_collection?.FindLinkHref(SirenRelations.LiveUpdates), href =>
            ApiClient.ListenForHackingPlugsAsync(ApiBaseUrl, href, new HackingPlugLiveHandlers(
                _liveUpdates.RequestReloadAsync, _liveUpdates.OnReconnectedAsync, _liveUpdates.OnConnectionLostAsync)));
    }

    /// <summary>Loads what the screen shows after a live notice, without marking it busy or clearing its status.</summary>
    private async Task ReloadLiveAsync()
    {
        if (!_liveUpdates.MayReload())
        {
            return;
        }

        await ReloadLiveAsync(_liveUpdates, () => LoadPlugsAsync(_liveUpdates.MayReload));
    }

    private void NotifyLiveUpdatesNoteChanged()
    {
        OnPropertyChanged(nameof(LiveUpdatesNote));
        OnPropertyChanged(nameof(HasLiveUpdatesNote));
    }

    private Task LoadPlugsAsync() => LoadPlugsAsync(() => true);

    /// <summary>
    /// Loads the plugs and the shown page of the selected plug's history. Only the newest load is shown, so a slow answer
    /// never contradicts the archived switch.
    /// </summary>
    /// <param name="mayShow">Asked once the plugs arrive: a live reload gives way to what the user started meanwhile.</param>
    private async Task LoadPlugsAsync(Func<bool> mayShow)
    {
        var generation = ++_plugsGeneration;
        var collection = await GetAsync(_plugsHref);
        if (ShowArchived)
        {
            collection = await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        }

        if (generation != _plugsGeneration || !mayShow())
        {
            return;
        }

        _collection = collection;
        IsLoaded = true;
        _liveUpdates.OnLoaded();
        CanWrite = collection.FindAction("create-hacking-plug") is not null;
        ShowPlugs([.. (collection.Entities ?? []).Select(ToListItem)]);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
        NotifyCommandsChanged();
        if (SelectedPlug is not null)
        {
            await LoadSelectedUsesAsync();
        }
    }

    /// <summary>Refills the list. The selected plug stays selected, with its history, while it is in the list.</summary>
    private void ShowPlugs(HackingPlugListItem[] plugs)
    {
        var selected = plugs.FirstOrDefault(item => item.Plug.PlugId == SelectedPlug?.Plug.PlugId);
        _isRefilling = true;
        try
        {
            ReplaceAll(Plugs, plugs);
        }
        finally
        {
            _isRefilling = false;
        }

        if (selected is null)
        {
            SelectedPlug = null;
            return;
        }

        _selectedPlug = selected;
        OnPropertyChanged(nameof(SelectedPlug));
        OnPropertyChanged(nameof(ToggleArchivedLabel));
    }

    /// <summary>
    /// Loads the shown page of the selected plug's history, or its first page. A failure is shown in place of the
    /// history, because the status message may still tell what happened to the plug. The failure of an older load than
    /// the newest is not shown.
    /// </summary>
    private async Task LoadSelectedUsesAsync()
    {
        var generation = ++_usesGeneration;
        try
        {
            await LoadUsesAsync(
                _usesPage?.FindLinkHref("self") ?? SelectedPlug?.Resource.FindLinkHref(SirenRelations.HackingPlugUses), generation);
        }
        catch (Exception failure) when (IsExpectedFailure(failure)
                                        && failure is not ManagementApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            if (generation == _usesGeneration)
            {
                _usesFailure = Report(failure);
                OnPropertyChanged(nameof(UsesPlaceholder));
                OnPropertyChanged(nameof(HasUsesPlaceholder));
            }
        }
    }

    private Task LoadUsesAsync(string? href) => LoadUsesAsync(href, ++_usesGeneration);

    /// <summary>Loads a page of the history. Only the newest load is shown, so a slow answer never shows another plug's uses.</summary>
    private async Task LoadUsesAsync(string? href, int generation)
    {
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
        await ShowEditorAsync(editor, submission,
            () => ReloadAsync(string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.created"), editor.Name.Trim())),
            "hackingPlugs.createUnanswered");
    }

    /// <summary>
    /// Shows the editor, then tells how its last save ended. The window can be closed during a save, so the save is
    /// awaited here too.
    /// </summary>
    /// <param name="unansweredKey">The text for a save whose answer was lost, so it may have been done.</param>
    private async Task ShowEditorAsync(
        HackingPlugEditorViewModel editor, Submission submission, Func<Task> showSaved, string unansweredKey)
    {
        await _dialogs.ShowEditorAsync(editor);
        if (submission.Save is not { } save)
        {
            return;
        }

        var isClosedEarly = !save.IsCompleted;
        await save;
        if (submission.IsDone)
        {
            await showSaved();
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
            await SubmitAsync(action, body);
            submission.IsDone = true;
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
        await ShowEditorAsync(editor, submission, () => ReloadAsync(Translate("actions.completed")), "hackingPlugs.editUnanswered");
    }

    /// <summary>
    /// The server prints a limited number of cards at once. The selected plug comes first, so its card can be seen
    /// however long the list is.
    /// </summary>
    private async Task PreviewCardsAsync()
    {
        var isLimited = Plugs.Count > MaxPreviewCards;
        var plugIds = Plugs.OrderByDescending(item => item == SelectedPlug).Take(MaxPreviewCards).Select(item => item.Plug.PlugId);
        var pdf = await DownloadCardsAsync("preview-hacking-plug-cards", plugIds);
        if (!await _dialogs.PreviewPdfAsync(pdf, CardsPreviewFileName))
        {
            StatusMessage = Translate("cardTemplates.previewFailed");
        }
        else if (isLimited)
        {
            StatusMessage = string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.previewLimited"), MaxPreviewCards);
        }
    }

    /// <summary>
    /// Offers the plugs in the list, with only the selected one ticked, because a print stops the older card of every
    /// ticked plug. The dialog stays open after a cancelled file picker or a refusal.
    /// </summary>
    private async Task PrintCardsAsync()
    {
        var choices = Plugs.Select(item => new CardPrintChoice(item.Plug.PlugId, item.Name, isSelected: item == SelectedPlug));
        var editor = new CardPrintViewModel(Localizer, Locale, CardTexts, choices, async editor =>
        {
            var isSaved = false;
            var isDone = await SubmitEditorAsync(editor, async () => isSaved = await editor.SavePdfAsync(
                print => _dialogs.SavePdfAsync(print, CardsFileName, Translate("players.cardsFileType")),
                () => DownloadCardsAsync("print-hacking-plug-cards", editor.SelectedIds)), null);
            return isDone && isSaved;
        });
        await _dialogs.ShowCardPrintAsync(editor);
        var (isSaved, unseenError) = await editor.FinishAsync();
        if (isSaved)
        {
            await ReloadAsync(Translate("hackingPlugs.cardsSaved"));
        }
        else if (unseenError is not null)
        {
            StatusMessage = unseenError;
        }
    }

    private Task<byte[]> DownloadCardsAsync(string actionName, IEnumerable<Guid> plugIds) =>
        ApiClient.DownloadActionAsync(ApiBaseUrl, _collection?.FindAction(actionName) ?? throw MissingAction(),
            JsonSerializer.SerializeToElement(new { plugIds }), PdfMediaType, Locale);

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

    private Task ReloadAsync(string result) => ReportAndReloadAsync(result, LoadPlugsAsync, "workbenchProducts.notReloaded");

    private HackingPlugListItem ToListItem(SirenSubEntity resource)
    {
        var plug = SirenProperties.Read<HackingPlugProperties>(resource.Properties);
        var isGuarantee = plug.Kind == HackingPlugProperties.Guarantee;
        return new HackingPlugListItem(
            resource,
            plug,
            NameWithTags(plug),
            Translate($"hackingPlugs.{plug.Kind}"),
            isGuarantee
                ? string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.guaranteePower"), plug.Level)
                : string.Format(CultureInfo.CurrentCulture, Translate("hackingPlugs.boostPower"),
                    plug.BoostLevels?.ToString("0.##", CultureInfo.CurrentCulture), plug.CeilingDifficulty),
            Translate($"hackingPlugs.{plug.UsageMode}"),
            plug.RemainingUses?.ToString(CultureInfo.CurrentCulture) ?? Translate("hackingPlugs.unlimited"));
    }

    /// <summary>The name, marked when the plug is archived and when it can't be used because its card was never printed.</summary>
    private string NameWithTags(HackingPlugProperties plug)
    {
        var name = plug.IsArchived ? $"{plug.Name} {Translate("hackingPlugs.archivedTag")}" : plug.Name;
        return plug.HasCode ? name : $"{name} {Translate("hackingPlugs.noCodeTag")}";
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

        public bool IsDone { get; set; }
    }
}
