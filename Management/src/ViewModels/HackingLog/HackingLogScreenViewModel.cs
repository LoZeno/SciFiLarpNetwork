using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.HackingLog;
using SciFiLarpNetwork.Management.Api.Networks;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.HackingLog;

/// <summary>
/// The hacking log screen: a paged, filtered, read-only list of what happened with hacking, newest first, and the
/// selected entry's details. While the first page is shown, live updates load it again with the same filters; the entry
/// whose details are open stays open, even when newer entries push it off the page. A slower answer for earlier filters
/// never replaces a newer one.
/// </summary>
public sealed class HackingLogScreenViewModel : ScreenViewModel, IDisposable
{
    private static readonly string[] Kinds =
        ["challengeStarted", "challengeSucceeded", "challengeFailed", "challengeTargetChanged", "challengeNothingLeft",
            "targetOpened", "itemDeleted", "itemRestored", "itemEncrypted", "itemCopied", "levelGiven", "breachStarted",
            "breachEnded", "storyChanged", "storyPutBack", "storyPlanted", "alertRaised", "hackFound",
            "hackOriginFound", "storyFlagged", "storyNotProvenFake", "storyFlagRemoved"];

    private static readonly HackingLogActor GameMasters = new((Guid?)null);
    private readonly string _logHref;
    private readonly AsyncCommand _reloadAfterLocaleChangeCommand;
    private readonly AsyncCommand _filterCommand;
    private readonly AsyncCommand _liveReloadCommand;
    private readonly ScreenLiveUpdates _liveUpdates;
    private SirenEntity? _log;
    private HackingLogProperties? _page;
    private HackingLogEntryProperties[] _entries = [];
    private HackingLogEntryProperties? _details;
    private NetworkProperties[] _networks = [];
    private CharacterProperties[] _foundCharacters = [];
    private CharacterProperties? _actingCharacter;
    private HackingLogListItem? _selectedEntry;
    private HackingLogOption<Guid?>? _selectedEvent;
    private HackingLogOption<DateOnly?>? _selectedDay;
    private HackingLogOption<HackingLogActor>? _selectedActor;
    private HackingLogOption<Guid?>? _selectedNetwork;
    private HackingLogOption<string>? _selectedKind;
    private HackingLogDatapad? _datapad;
    private Guid? _breachId;
    private string _characterSearch = string.Empty;
    private string? _characterSearchMessage;
    private string _targetSearch = string.Empty;
    private int _loadGeneration;

    // The filters on screen were not loaded, so the links of the page shown must not be followed.
    private bool _areFiltersAwaitingLoad;

    // Refilling a list makes its control clear the selection; that must not count as the user choosing nothing.
    private bool _isRefreshingLists;

    /// <param name="datapad">The datapad whose entries are shown first; <see langword="null"/> for the whole log.</param>
    public HackingLogScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        string apiBaseUrl,
        string locale,
        string logHref,
        HackingLogDatapad? datapad = null)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _logHref = logHref;
        _datapad = datapad;
        _reloadAfterLocaleChangeCommand = new AsyncCommand(ReloadAfterLocaleChangeAsync, HandleUnexpectedFailure);
        _filterCommand = new AsyncCommand(() => RunLoadAsync(LoadFilteredAsync), HandleUnexpectedFailure);
        _liveReloadCommand = new AsyncCommand(ReloadFirstPageAsync, HandleUnexpectedFailure);
        _liveUpdates = new ScreenLiveUpdates("messages.liveUpdatesInterrupted", "hackingLog.liveUpdatesUnavailable",
            NotifyLiveUpdatesNoteChanged, () => _liveReloadCommand.Execute(null));
        ReloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure, () => !IsBusy);
        SearchCommand = new AsyncCommand(() => RunLoadAsync(LoadFilteredAsync), HandleUnexpectedFailure, () => !IsBusy && CanFilter);
        FindCharactersCommand = new AsyncCommand(() => RunAsync(FindCharactersAsync), HandleUnexpectedFailure,
            () => !IsBusy && CanFilter && !string.IsNullOrWhiteSpace(CharacterSearch));
        ClearFiltersCommand = new AsyncCommand(() => RunLoadAsync(ClearFiltersAsync), HandleUnexpectedFailure, () => !IsBusy && CanFilter);
        ShowBreachCommand = new AsyncCommand(() => RunLoadAsync(ShowBreachAsync), HandleUnexpectedFailure,
            () => !IsBusy && _details?.BreachId is { } breach && breach != _breachId);
        PreviousCommand = new AsyncCommand(() => RunLoadAsync(() => FollowAsync(SirenRelations.Previous)), HandleUnexpectedFailure,
            () => !IsBusy && _log?.FindLinkHref(SirenRelations.Previous) is not null);
        NextCommand = new AsyncCommand(() => RunLoadAsync(() => FollowAsync(SirenRelations.Next)), HandleUnexpectedFailure,
            () => !IsBusy && _log?.FindLinkHref(SirenRelations.Next) is not null);
        RefreshOptions();
    }

    public AsyncCommand ReloadCommand { get; }

    public AsyncCommand SearchCommand { get; }

    public AsyncCommand FindCharactersCommand { get; }

    /// <summary>Goes back to what the screen shows when it opens: every entry of the default event.</summary>
    public AsyncCommand ClearFiltersCommand { get; }

    /// <summary>Lists every entry of the network breach the selected entry is part of.</summary>
    public AsyncCommand ShowBreachCommand { get; }

    public AsyncCommand PreviousCommand { get; }

    public AsyncCommand NextCommand { get; }

    public ObservableCollection<HackingLogListItem> Entries { get; } = [];

    public ObservableCollection<HackingLogOption<Guid?>> Events { get; } = [];

    /// <summary>The game days of the chosen event, or of every event.</summary>
    public ObservableCollection<HackingLogOption<DateOnly?>> Days { get; } = [];

    /// <summary>Everyone, the game masters, the character filtered on and the characters the last search found.</summary>
    public ObservableCollection<HackingLogOption<HackingLogActor>> Actors { get; } = [];

    public ObservableCollection<HackingLogOption<Guid?>> Networks { get; } = [];

    public ObservableCollection<HackingLogOption<string>> KindOptions { get; } = [];

    /// <summary>
    /// The entry highlighted in the list. It is <see langword="null"/> while the entry whose details are open is not on
    /// the page shown.
    /// </summary>
    public HackingLogListItem? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (_selectedEntry == value || _isRefreshingLists)
            {
                return;
            }

            _selectedEntry = value;
            OnPropertyChanged();
            ShowDetails(_entries.FirstOrDefault(entry => entry.EntryId == value?.EntryId));
        }
    }

    /// <summary>Choosing another event shows all its days.</summary>
    public HackingLogOption<Guid?>? SelectedEvent
    {
        get => _selectedEvent;
        set
        {
            if (!IsNewChoice(_selectedEvent, value))
            {
                return;
            }

            _selectedEvent = value;
            _selectedDay = null;
            OnPropertyChanged();
            RefreshDays();
            _filterCommand.Execute(null);
        }
    }

    public HackingLogOption<DateOnly?>? SelectedDay
    {
        get => _selectedDay;
        set => Choose(ref _selectedDay, value, nameof(SelectedDay));
    }

    public HackingLogOption<HackingLogActor>? SelectedActor
    {
        get => _selectedActor;
        set
        {
            if (!IsNewChoice(_selectedActor, value))
            {
                return;
            }

            _actingCharacter = KnownCharacters().FirstOrDefault(character => character.CharacterId == value?.Value?.CharacterId);
            Choose(ref _selectedActor, value, nameof(SelectedActor));
        }
    }

    public HackingLogOption<Guid?>? SelectedNetwork
    {
        get => _selectedNetwork;
        set => Choose(ref _selectedNetwork, value, nameof(SelectedNetwork));
    }

    public HackingLogOption<string>? SelectedKind
    {
        get => _selectedKind;
        set => Choose(ref _selectedKind, value, nameof(SelectedKind));
    }

    public string CharacterSearch
    {
        get => _characterSearch;
        set
        {
            if (_characterSearch == value)
            {
                return;
            }

            _characterSearch = value;
            OnPropertyChanged();
            FindCharactersCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>What the last character search found.</summary>
    public string? CharacterSearchMessage
    {
        get => _characterSearchMessage;
        private set
        {
            _characterSearchMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasCharacterSearchMessage));
        }
    }

    public bool HasCharacterSearchMessage => CharacterSearchMessage is not null;

    /// <summary>Part of the target's name; it is applied by <see cref="SearchCommand"/>.</summary>
    public string TargetSearch
    {
        get => _targetSearch;
        set
        {
            if (_targetSearch == value)
            {
                return;
            }

            _targetSearch = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Says that only one datapad's or one breach's entries are listed. Those filters have no field of their own.
    /// </summary>
    public string? FilterNote => _breachId is not null ? Translate("hackingLog.breachShown")
        : _datapad is { } datapad ? string.Format(CultureInfo.CurrentCulture, Translate("hackingLog.datapadShown"), datapad.Name)
        : null;

    /// <summary>Whether the log is known, so a filter can be applied.</summary>
    public bool CanFilter => _log is not null;

    public bool HasFilterNote => FilterNote is not null;

    /// <summary>Why the list may be out of date: live updates are missing or a live reload failed.</summary>
    public string? LiveUpdatesNote => DescribeNote(_liveUpdates);

    public bool HasLiveUpdatesNote => LiveUpdatesNote is not null;

    public string PageText => _page is { } page
        ? string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount)
        : string.Empty;

    public string? Placeholder => _page is null || Entries.Count > 0 ? null
        : Translate(IsFiltered ? "common.noResults" : "hackingLog.empty");

    public bool HasPlaceholder => Placeholder is not null;

    /// <summary>The open entry, one line for each thing the log knows about it.</summary>
    public IReadOnlyList<HackingLogDetailLine> Details { get; private set; } = [];

    public bool HasDetails => _details is not null;

    public bool HasBreach => _details?.BreachId is not null;

    public string? DetailsPlaceholder => HasDetails ? null : Translate("hackingLog.selectEntry");

    public bool HasDetailsPlaceholder => DetailsPlaceholder is not null;

    public string Heading => Translate("api.hackingLog");

    public string DetailsHeading => Translate("hackingLog.details");

    public string EventLabel => Translate("hackingLog.event");

    public string DayLabel => Translate("hackingLog.day");

    public string ActorLabel => Translate("hackingLog.whoActed");

    public string FindCharacterLabel => Translate("hackingLog.findCharacter");

    public string FindCharacterPlaceholderLabel => Translate("hackingLog.findCharacterPlaceholder");

    public string NetworkLabel => Translate("hackingLog.network");

    public string KindLabel => Translate("hackingLog.kind");

    public string TargetSearchLabel => Translate("hackingLog.searchTarget");

    public string SearchLabel => Translate("players.search");

    public string ClearFiltersLabel => Translate("hackingLog.clearFilters");

    public string ShowBreachLabel => Translate("hackingLog.showBreach");

    public string ReloadLabel => Translate("common.reload");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    private bool IsFiltered => SelectedEvent?.Value is not null || SelectedDay?.Value is not null || SelectedActor?.Value is not null
        || SelectedNetwork?.Value is not null || SelectedKind?.Value is not null || !string.IsNullOrWhiteSpace(TargetSearch)
        || HasFilterNote;

    public override Task LoadAsync() => RunLoadAsync(async () =>
    {
        await LoadFilteredAsync();
        if (_log is null)
        {
            // A newer load replaced this one, and opens the rest of the screen.
            return;
        }

        await StartListeningAsync();
        await LoadNetworksAsync();
    });

    /// <summary>Stops listening to live updates.</summary>
    public void Dispose() => _liveUpdates.Dispose();

    private protected override void OnLocaleChanged()
    {
        RefreshOptions();
        RefreshDetails();
        CharacterSearchMessage = null;
        foreach (var property in typeof(HackingLogScreenViewModel).GetProperties().Where(property =>
                     property.Name.EndsWith("Label", StringComparison.Ordinal)
                     || property.Name.EndsWith("Heading", StringComparison.Ordinal)
                     || property.Name.EndsWith("Note", StringComparison.Ordinal)
                     || property.Name.EndsWith("Text", StringComparison.Ordinal)
                     || property.Name.EndsWith("Placeholder", StringComparison.Ordinal)))
        {
            OnPropertyChanged(property.Name);
        }

        _reloadAfterLocaleChangeCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     ReloadCommand, SearchCommand, FindCharactersCommand, ClearFiltersCommand, ShowBreachCommand,
                     PreviousCommand, NextCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Whether the user chose something else. A control that clears its selection while its list is refilled reports
    /// <see langword="null"/>, which no list offers.
    /// </summary>
    private bool IsNewChoice<T>(HackingLogOption<T>? current, HackingLogOption<T>? value) =>
        CanFilter && !_isRefreshingLists && value is not null && value != current;

    private void Choose<T>(ref HackingLogOption<T>? current, HackingLogOption<T>? value, string property)
    {
        if (!IsNewChoice(current, value))
        {
            return;
        }

        current = value;
        OnPropertyChanged(property);
        _filterCommand.Execute(null);
    }

    /// <summary>
    /// Runs a load the user asked for. A live reload asked for meanwhile waits until the load has ended and its failure is
    /// shown, so it cannot bring back the filters before, and the failure cannot appear over what it loaded.
    /// </summary>
    private Task RunLoadAsync(Func<Task> load) => _liveUpdates.HoldReloadsAsync(() => RunAsync(load));

    /// <summary>Loads the first page of the entries the filters ask for.</summary>
    private async Task LoadFilteredAsync()
    {
        _areFiltersAwaitingLoad = true;
        if (_log is not { } log)
        {
            await LoadPageAsync(_datapad?.Href ?? _logHref, keepDetails: false);
            return;
        }

        var filter = log.FindAction("filter-hacking-log") ?? throw MissingAction();
        await LoadPageAsync(filter.ToQueryHref(new Dictionary<string, string?>
        {
            ["eventId"] = SelectedEvent?.Value?.ToString("D"),
            ["allEvents"] = SelectedEvent is { Value: null } ? "true" : null,
            ["day"] = SelectedDay?.Value?.ToString("O", CultureInfo.InvariantCulture),
            ["characterId"] = SelectedActor?.Value?.CharacterId?.ToString("D"),
            ["gameMasters"] = SelectedActor?.Value == GameMasters ? "true" : null,
            ["networkId"] = SelectedNetwork?.Value?.ToString("D"),
            ["kind"] = SelectedKind?.Value,
            ["search"] = TargetSearch,
            ["datapadId"] = _datapad?.DatapadId.ToString("D"),
            ["breachId"] = _breachId?.ToString("D")
        }), keepDetails: false);
    }

    private Task ReloadAfterLocaleChangeAsync() => CanFilter ? RunLoadAsync(ReloadShownPageAsync) : LoadAsync();

    /// <summary>Loads the page shown again, because the API's texts and errors follow the language.</summary>
    private Task ReloadShownPageAsync() => !_areFiltersAwaitingLoad && _log?.FindLinkHref("self") is { } shown
        ? LoadPageAsync(shown, keepDetails: true)
        : LoadFilteredAsync();

    private Task FollowAsync(string relation) => _areFiltersAwaitingLoad
        ? LoadFilteredAsync()
        : LoadPageAsync(_log?.FindLinkHref(relation) ?? throw MissingAction(), keepDetails: false);

    /// <param name="keepDetails">
    /// Whether the open entry stays open when it is not on the loaded page. It does when the same page is loaded again;
    /// after the user filtered or changed page, the details would belong to an entry the user left.
    /// </param>
    private async Task LoadPageAsync(string href, bool keepDetails)
    {
        var generation = ++_loadGeneration;
        SirenEntity log;
        try
        {
            log = await GetAsync(href);
        }
        catch (Exception failure) when (generation != _loadGeneration && IsExpectedFailure(failure)
                                        && failure is not ManagementApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            // A newer load replaced this one, so its failure says nothing about the list shown.
            return;
        }

        if (generation != _loadGeneration)
        {
            return;
        }

        _log = log;
        _areFiltersAwaitingLoad = false;
        _page = SirenProperties.Read<HackingLogProperties>(log.Properties);
        _entries = [.. (log.Entities ?? []).Select(entity => SirenProperties.Read<HackingLogEntryProperties>(entity.Properties))];
        IsLoaded = true;
        _liveUpdates.OnLoaded();
        RefreshEvents(_page.EventId);
        RefreshDays();
        RefreshEntries();
        var open = _entries.FirstOrDefault(entry => entry.EntryId == _details?.EntryId);
        ShowDetails(open ?? (keepDetails ? _details : null));
        foreach (var name in new[]
                 {
                     nameof(PageText), nameof(Placeholder), nameof(HasPlaceholder), nameof(FilterNote), nameof(HasFilterNote),
                     nameof(CanFilter)
                 })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    /// <summary>
    /// Shows new entries. Only the first page is loaded again: on a later page every entry would move while the user reads.
    /// </summary>
    private async Task ReloadFirstPageAsync()
    {
        if (!_liveUpdates.MayReload() || _page is not { PageNumber: 1 } || _log?.FindLinkHref("self") is not { } shown)
        {
            return;
        }

        if (_areFiltersAwaitingLoad)
        {
            await RunLoadAsync(LoadFilteredAsync);
            return;
        }

        await ReloadLiveAsync(_liveUpdates, () => LoadPageAsync(shown, keepDetails: true));
    }

    private Task StartListeningAsync() =>
        _liveUpdates.StartAsync(_log?.FindLinkHref(SirenRelations.LiveUpdates), href =>
            ApiClient.ListenForHackingLogAsync(ApiBaseUrl, href,
                new HackingLogLiveHandlers(_liveUpdates.RequestReloadAsync, _liveUpdates.OnReconnectedAsync,
                    _liveUpdates.OnConnectionLostAsync)));

    private void NotifyLiveUpdatesNoteChanged()
    {
        OnPropertyChanged(nameof(LiveUpdatesNote));
        OnPropertyChanged(nameof(HasLiveUpdatesNote));
    }

    /// <summary>Loads the networks to filter on, the disabled ones too, because the log keeps their entries.</summary>
    private async Task LoadNetworksAsync()
    {
        var networks = await GetAsync(_log?.FindLinkHref(SirenRelations.Networks) ?? throw MissingAction());
        networks = await GetAsync(networks.FindLinkHref(SirenRelations.WithDisabled) ?? throw MissingAction());
        _networks = [.. (networks.Entities ?? []).Select(entity => SirenProperties.Read<NetworkProperties>(entity.Properties))];
        RefreshNetworks();
    }

    /// <summary>Finds the archived characters too, because the log keeps their entries.</summary>
    private async Task FindCharactersAsync()
    {
        CharacterSearchMessage = null;
        var characters = await GetAsync(_log?.FindLinkHref(SirenRelations.Characters) ?? throw MissingAction());
        var search = characters.FindAction("search-characters") ?? throw MissingAction();
        var results = await GetAsync(search.ToQueryHref(new Dictionary<string, string?>
        {
            ["search"] = CharacterSearch,
            ["includeArchived"] = "true"
        }));
        _foundCharacters = [.. (results.Entities ?? []).Select(entity => SirenProperties.Read<CharacterProperties>(entity.Properties))];
        RefreshActors();
        CharacterSearchMessage = _foundCharacters.Length == 0
            ? Translate("hackingLog.noCharacters")
            : results.FindLinkHref(SirenRelations.Next) is not null
            ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.moreMatches"), _foundCharacters.Length)
            : string.Format(CultureInfo.CurrentCulture, Translate("hackingLog.charactersFound"), _foundCharacters.Length, ActorLabel);
    }

    private Task ClearFiltersAsync()
    {
        ResetFilters();
        _selectedEvent = null;
        OnPropertyChanged(nameof(SelectedEvent));
        return LoadFilteredAsync();
    }

    private Task ShowBreachAsync()
    {
        var breachId = _details?.BreachId;
        ResetFilters();
        _breachId = breachId;
        _selectedEvent = Events.FirstOrDefault(option => option.Value is null);
        OnPropertyChanged(nameof(SelectedEvent));
        return LoadFilteredAsync();
    }

    private void ResetFilters()
    {
        _datapad = null;
        _breachId = null;
        _actingCharacter = null;
        _selectedDay = null;
        _selectedActor = null;
        _selectedNetwork = null;
        _selectedKind = null;
        TargetSearch = string.Empty;
        CharacterSearch = string.Empty;
        CharacterSearchMessage = null;
        RefreshOptions();
    }

    private void RefreshOptions()
    {
        RefreshEvents(SelectedEvent?.Value);
        RefreshDays();
        RefreshActors();
        RefreshNetworks();
        Refill(KindOptions, ref _selectedKind, nameof(SelectedKind),
        [
            new HackingLogOption<string>(null, Translate("hackingLog.allKinds")),
            .. Kinds.Select(kind => new HackingLogOption<string>(kind, Translate($"hackingLog.kind.{kind}")))
        ]);
    }

    /// <summary>Lists the events, choosing the one whose entries are shown.</summary>
    private void RefreshEvents(Guid? shownEventId)
    {
        if (_page is not { } page)
        {
            return;
        }

        _selectedEvent = new HackingLogOption<Guid?>(shownEventId, string.Empty);
        Refill(Events, ref _selectedEvent, nameof(SelectedEvent),
        [
            new HackingLogOption<Guid?>(null, Translate("hackingLog.allEvents")),
            .. page.Events.Select(larpEvent => new HackingLogOption<Guid?>(larpEvent.EventId, $"#{larpEvent.Number} {larpEvent.Name}"))
        ]);
    }

    private void RefreshDays()
    {
        var chosen = SelectedDay?.Value;
        var days = (_page?.Events ?? [])
            .Where(larpEvent => SelectedEvent?.Value is not { } eventId || larpEvent.EventId == eventId)
            .SelectMany(larpEvent => larpEvent.Days)
            .Concat(chosen is { } day ? [day] : [])
            .Distinct()
            .Order();
        Refill(Days, ref _selectedDay, nameof(SelectedDay),
        [
            new HackingLogOption<DateOnly?>(null, Translate("hackingLog.allDays")),
            .. days.Select(day => new HackingLogOption<DateOnly?>(day, day.ToString("d", CultureInfo.CurrentCulture)))
        ]);
    }

    private void RefreshActors() =>
        Refill(Actors, ref _selectedActor, nameof(SelectedActor),
        [
            new HackingLogOption<HackingLogActor>(null, Translate("hackingLog.everyone")),
            new HackingLogOption<HackingLogActor>(GameMasters, Translate("hackingLog.gameMasters")),
            .. KnownCharacters().Select(character =>
                new HackingLogOption<HackingLogActor>(new HackingLogActor(character.CharacterId), CharacterName(character)))
        ]);

    private void RefreshNetworks() =>
        Refill(Networks, ref _selectedNetwork, nameof(SelectedNetwork),
        [
            new HackingLogOption<Guid?>(null, Translate("hackingLog.allNetworks")),
            .. _networks.Select(network => new HackingLogOption<Guid?>(network.NetworkId,
                network.IsEnabled ? network.Name : $"{network.Name} {Translate("networks.disabledTag")}"))
        ]);

    /// <summary>The character filtered on stays in the list when a later search does not find it.</summary>
    private IEnumerable<CharacterProperties> KnownCharacters() =>
        (_actingCharacter is { } acting ? [acting] : Array.Empty<CharacterProperties>())
        .Concat(_foundCharacters)
        .DistinctBy(character => character.CharacterId);

    private string CharacterName(CharacterProperties character)
    {
        var name = $"#{character.Number} {character.Name} — {character.PlayerDisplayName}";
        return character.IsArchived ? $"{name} {Translate("characters.archivedTag")}" : name;
    }

    /// <summary>
    /// Refills a filter's list and keeps its choice, or takes the first one, which filters nothing. An unchanged list is
    /// left alone, so a live update does not close a list the user has just opened.
    /// </summary>
    private void Refill<T>(
        ObservableCollection<HackingLogOption<T>> options,
        ref HackingLogOption<T>? selected,
        string property,
        IReadOnlyList<HackingLogOption<T>> latest)
    {
        var chosen = selected is { } current ? current.Value : default;
        if (!options.SequenceEqual(latest))
        {
            _isRefreshingLists = true;
            try
            {
                ReplaceAll(options, latest);
            }
            finally
            {
                _isRefreshingLists = false;
            }
        }

        selected = options.FirstOrDefault(option => EqualityComparer<T>.Default.Equals(option.Value, chosen)) ?? options[0];
        OnPropertyChanged(property);
    }

    private void RefreshEntries()
    {
        _isRefreshingLists = true;
        try
        {
            ReplaceAll(Entries, _entries.Select(ToListItem));
        }
        finally
        {
            _isRefreshingLists = false;
        }
    }

    private void ShowDetails(HackingLogEntryProperties? entry)
    {
        _details = entry;
        _selectedEntry = Entries.FirstOrDefault(item => item.EntryId == entry?.EntryId);
        OnPropertyChanged(nameof(SelectedEntry));
        RefreshDetails();
        NotifyCommandsChanged();
    }

    private void RefreshDetails()
    {
        Details = _details is { } entry ? [.. DescribeDetails(entry)] : [];
        foreach (var name in new[]
                 {
                     nameof(Details), nameof(HasDetails), nameof(HasBreach), nameof(DetailsPlaceholder), nameof(HasDetailsPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private HackingLogListItem ToListItem(HackingLogEntryProperties entry) =>
        new(entry.EntryId,
            FormatTime(entry.OccurredAtUtc),
            Translate($"hackingLog.kind.{entry.Kind}"),
            WhoActed(entry),
            TargetText(entry),
            string.Join(" · ", new[] { entry.NetworkName, DeviceText(entry) }.OfType<string>()),
            string.Join(" · ", new[]
            {
                entry.Difficulty is { } difficulty ? $"{Translate("hackingLog.difficulty")}: {difficulty}" : null,
                entry.CharacterLevel is { } level ? $"{Translate("hackingLog.characterLevel")}: {level}" : null,
                entry.OldLevel is { } oldLevel ? $"{Translate("hackingLog.oldLevel")}: {oldLevel}" : null,
                entry.NewLevel is { } newLevel ? $"{Translate("hackingLog.newLevel")}: {newLevel}" : null
            }.OfType<string>()));

    private IEnumerable<HackingLogDetailLine> DescribeDetails(HackingLogEntryProperties entry) =>
        new (string Key, string? Value)[]
            {
                ("hackingLog.time", FormatTime(entry.OccurredAtUtc)),
                ("hackingLog.kind", Translate($"hackingLog.kind.{entry.Kind}")),
                ("hackingLog.failure", entry.Failure is { } failure ? Translate($"hackingLog.failure.{failure}") : null),
                ("hackingLog.whoActed", WhoActed(entry)),
                ("hackingLog.target", TargetText(entry)),
                ("hackingLog.network", entry.NetworkName),
                ("hackingLog.device", DeviceText(entry)),
                ("hackingLog.difficulty", entry.Difficulty?.ToString(CultureInfo.CurrentCulture)),
                ("hackingLog.characterLevel", entry.CharacterLevel?.ToString(CultureInfo.CurrentCulture)),
                ("hackingLog.plug", entry.PlugName),
                ("hackingLog.oldLevel", entry.OldLevel?.ToString(CultureInfo.CurrentCulture)),
                ("hackingLog.newLevel", entry.NewLevel?.ToString(CultureInfo.CurrentCulture))
            }
            .Where(line => line.Value is not null)
            .Select(line => new HackingLogDetailLine(Translate(line.Key), line.Value!));

    private string WhoActed(HackingLogEntryProperties entry) =>
        entry.Character is { } character ? $"#{character.Number} {character.Name}"
        : entry.AdministratorName ?? Translate("hackingLog.unknown");

    private string TargetText(HackingLogEntryProperties entry) => $"{Translate($"hackingTargets.{entry.Target}")}: {entry.TargetName}";

    private string? DeviceText(HackingLogEntryProperties entry) =>
        entry.DeviceName ?? (entry.DeviceId is null ? null : Translate("hackingLog.unknown"));

    private static string FormatTime(DateTimeOffset value) => value.ToLocalTime().ToString("G", CultureInfo.CurrentCulture);
}
