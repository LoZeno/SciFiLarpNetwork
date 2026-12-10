using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Datapads;
using SciFiLarpNetwork.Management.Api.EventPrints;
using SciFiLarpNetwork.Management.Api.Items;
using SciFiLarpNetwork.Management.Api.LarpEvents;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.Substances;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>
/// The event printing screen: the paged event list of the Events screen, without archived events, and the selected
/// event's print list in its four groups. Readers browse and preview; administrators change the list and print. A print
/// saves each group's files in one folder and reports each group as saved, with nothing to print, or failed. Failed
/// groups can be tried again: an unchanged group keeps its run, so parts already printed make no new copies; a group
/// changed since prints with a new run and new copies, and its old files are named for their copies to be deactivated.
/// </summary>
public sealed class EventPrintScreenViewModel : ScreenViewModel
{
    private const string PdfMediaType = "application/pdf";
    private const string IsoDate = "yyyy-MM-dd";
    private const string OpenStatus = "open";
    private const string ItemKind = "item";
    private const string SubstanceKind = "substance";
    private const string DatapadKind = "datapad";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] GroupOrder = ["items", "ingredients", "substances", "datapads"];
    private static readonly string[] KindOrder = [ItemKind, SubstanceKind, DatapadKind];

    private readonly IEventPrintDialogService _dialogs;
    private readonly string _eventsHref;
    private readonly TimeProvider _timeProvider;
    private readonly AsyncCommand _loadPrintListCommand;
    private readonly Dictionary<string, SirenEntity> _catalogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyDictionary<Guid, (string Name, bool IsArchived)>> _types = new(StringComparer.Ordinal);
    private SirenEntity? _events;
    private SirenEntity? _printList;
    private EventPrintListProperties? _list;
    private EventPrintEventListItem? _selectedEvent;
    private EventPrintGroupListItem? _selectedGroup;
    private EventPrintEntryListItem? _selectedEntry;
    private readonly Dictionary<Guid, PrintRun> _failedRuns = [];

    // Each event's last results, which may name old files to discard; selecting another event must not lose them.
    private readonly Dictionary<Guid, IReadOnlyList<string>> _results = [];
    private bool _isPrinting;

    // Clearing the event list makes its control clear the selection; that must not count as the user choosing nothing.
    private bool _isReplacingEvents;
    private int _eventLoadGeneration;
    private int _printListLoadGeneration;

    public EventPrintScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IEventPrintDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string eventsHref,
        TimeProvider timeProvider)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _eventsHref = eventsHref;
        _timeProvider = timeProvider;
        _loadPrintListCommand = new AsyncCommand(() => RunAsync(LoadPrintListCoreAsync), HandleUnexpectedFailure);
        PreviousCommand = new AsyncCommand(
            () => RunAsync(() => LoadEventsCoreAsync(_events?.FindLinkHref(SirenRelations.Previous))),
            HandleUnexpectedFailure,
            () => !IsBusy && _events?.FindLinkHref(SirenRelations.Previous) is not null);
        NextCommand = new AsyncCommand(
            () => RunAsync(() => LoadEventsCoreAsync(_events?.FindLinkHref(SirenRelations.Next))),
            HandleUnexpectedFailure,
            () => !IsBusy && _events?.FindLinkHref(SirenRelations.Next) is not null);
        RefreshCommand = new AsyncCommand(() => RunAsync(() => LoadEventsCoreAsync(_events?.FindLinkHref("self"))),
            HandleUnexpectedFailure, () => !IsBusy);
        AddCommand = new AsyncCommand(() => RunAsync(AddAsync), HandleUnexpectedFailure,
            () => !IsBusy && _printList?.FindAction("set-print-entry") is not null);
        ChangeCopiesCommand = new AsyncCommand(() => RunAsync(ChangeCopiesAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedEntry is { IsArchived: false } && _printList?.FindAction("set-print-entry") is not null);
        RemoveCommand = new AsyncCommand(() => RunAsync(RemoveAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedEntry is not null && _printList?.FindAction("remove-print-entry") is not null);
        PreviewCommand = new AsyncCommand(() => RunAsync(PreviewAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedGroup is { PartCount: > 0 } && _printList?.FindAction("preview-event-print") is not null);
        PrintCommand = new AsyncCommand(() => RunAsync(() => PrintingAsync(PrintAsync)), HandleUnexpectedFailure,
            () => !IsBusy && _printList?.FindAction("print-event-print") is not null);
        RetryCommand = new AsyncCommand(() => RunAsync(() => PrintingAsync(RetryAsync)), HandleUnexpectedFailure,
            () => !IsBusy && FailedRun is not null && _printList?.FindAction("print-event-print") is not null);
    }

    public AsyncCommand PreviousCommand { get; }

    public AsyncCommand NextCommand { get; }

    public AsyncCommand RefreshCommand { get; }

    public AsyncCommand AddCommand { get; }

    public AsyncCommand ChangeCopiesCommand { get; }

    public AsyncCommand RemoveCommand { get; }

    public AsyncCommand PreviewCommand { get; }

    public AsyncCommand PrintCommand { get; }

    public AsyncCommand RetryCommand { get; }

    public ObservableCollection<EventPrintEventListItem> Events { get; } = [];

    public ObservableCollection<EventPrintGroupListItem> Groups { get; } = [];

    public ObservableCollection<EventPrintEntryListItem> Entries { get; } = [];

    /// <summary>One line for each group of the last print, saying what was saved, left out, or failed.</summary>
    public ObservableCollection<string> PrintResults { get; } = [];

    public string EventPage { get; private set; } = string.Empty;

    public bool HasEventPage => !string.IsNullOrEmpty(EventPage);

    public string EventsHeading => Translate("api.events");

    public string PrintListHeading => _list is { } list
        ? string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.listHeadingFor"), list.EventNumber, list.EventName)
        : Translate("eventPrints.listHeading");

    public string GroupsLabel => Translate("eventPrints.groups");

    public string EntriesLabel => Translate("eventPrints.entries");

    public string ResultsHeading => Translate("eventPrints.resultsHeading");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string RefreshLabel => Translate("eventPrints.refresh");

    public string AddLabel => Translate("eventPrints.add");

    public string ChangeCopiesLabel => Translate("eventPrints.changeCopies");

    public string RemoveLabel => Translate("eventPrints.remove");

    public string PreviewLabel => Translate("eventPrints.preview");

    public string PrintLabel => Translate("eventPrints.print");

    public string RetryLabel => Translate("eventPrints.retry");

    /// <summary>Whether the list can change: the user may write and the event is Open.</summary>
    public bool CanEdit => _printList?.FindAction("set-print-entry") is not null;

    public bool CanRetry => FailedRun is not null;

    /// <summary>
    /// The selected event's failed run, waiting for a retry. Each event keeps its own, so printing another event does not
    /// lose it.
    /// </summary>
    private PrintRun? FailedRun => _list is { } list && _failedRuns.TryGetValue(list.EventId, out var run) ? run : null;

    /// <summary>False while a print or a retry runs: its results belong to the selected event.</summary>
    public bool CanChangeEvent => !_isPrinting;

    /// <summary>Tells administrators why a closed event's list cannot change.</summary>
    public string? ListNote => CanWrite && _list is { } list && list.EventStatus != OpenStatus
        ? Translate("eventPrints.closedNote")
        : null;

    public bool HasListNote => ListNote is not null;

    public string? EventsPlaceholder => IsLoaded && Events.Count == 0 ? Translate("eventPrints.noEvents") : null;

    public bool HasEventsPlaceholder => EventsPlaceholder is not null;

    public string? EntriesPlaceholder => _list is null
        ? Translate("eventPrints.selectEvent")
        : SelectedGroup is { Entries.Count: 0 } ? Translate("eventPrints.emptyGroup") : null;

    public bool HasEntriesPlaceholder => EntriesPlaceholder is not null;

    public bool HasPrintResults => PrintResults.Count > 0;

    public EventPrintEventListItem? SelectedEvent
    {
        get => _selectedEvent;
        set
        {
            if (_selectedEvent == value || _isReplacingEvents)
            {
                return;
            }

            if (!CanChangeEvent)
            {
                OnPropertyChanged();
                return;
            }

            _selectedEvent = value;
            OnPropertyChanged();
            _loadPrintListCommand.Execute(null);
        }
    }

    public EventPrintGroupListItem? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (_selectedGroup == value)
            {
                return;
            }

            _selectedGroup = value;
            OnPropertyChanged();
            var selectedId = SelectedEntry?.SubjectId;
            ReplaceAll(Entries, value?.Entries ?? []);
            SelectedEntry = Entries.FirstOrDefault(entry => entry.SubjectId == selectedId);
            OnPropertyChanged(nameof(EntriesPlaceholder));
            OnPropertyChanged(nameof(HasEntriesPlaceholder));
            NotifyCommandsChanged();
        }
    }

    public EventPrintEntryListItem? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (_selectedEntry == value)
            {
                return;
            }

            _selectedEntry = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
        }
    }

    public override Task LoadAsync() => RunAsync(() => LoadEventsCoreAsync(null));

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(EventsHeading), nameof(PrintListHeading), nameof(GroupsLabel), nameof(EntriesLabel),
                     nameof(ResultsHeading), nameof(PreviousLabel), nameof(NextLabel), nameof(RefreshLabel), nameof(AddLabel),
                     nameof(ChangeCopiesLabel), nameof(RemoveLabel), nameof(PreviewLabel), nameof(PrintLabel), nameof(RetryLabel),
                     nameof(ListNote), nameof(EventsPlaceholder), nameof(EntriesPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        _types.Clear();
        if (IsLoaded)
        {
            RefreshCommand.Execute(null);
        }
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     PreviousCommand, NextCommand, RefreshCommand, AddCommand, ChangeCopiesCommand, RemoveCommand, PreviewCommand,
                     PrintCommand, RetryCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Loads <paramref name="href"/>, or the first page of events; archived events stay hidden.</summary>
    private async Task LoadEventsCoreAsync(string? href)
    {
        var generation = ++_eventLoadGeneration;
        var collection = await GetAsync(href ?? _eventsHref);
        if (generation != _eventLoadGeneration)
        {
            return;
        }

        _events = collection;
        IsLoaded = true;
        var page = SirenProperties.Read<LarpEventCollectionProperties>(collection.Properties);
        EventPage = string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);
        OnPropertyChanged(nameof(EventPage));
        OnPropertyChanged(nameof(HasEventPage));
        var selectedId = SelectedEvent?.EventId;
        _isReplacingEvents = true;
        try
        {
            ReplaceAll(Events, (collection.Entities ?? []).Select(entity => ToEventItem(entity, page)));
        }
        finally
        {
            _isReplacingEvents = false;
        }

        _selectedEvent = Events.FirstOrDefault(item => item.EventId == selectedId);
        OnPropertyChanged(nameof(SelectedEvent));
        OnPropertyChanged(nameof(EventsPlaceholder));
        OnPropertyChanged(nameof(HasEventsPlaceholder));
        NotifyCommandsChanged();
        await LoadPrintListCoreAsync();
    }

    /// <summary>Loads the selected event's print list, keeping the selected group and entry when they still exist.</summary>
    private async Task LoadPrintListCoreAsync()
    {
        var generation = ++_printListLoadGeneration;
        var printList = SelectedEvent is { } selected ? await GetAsync(selected.PrintListHref) : null;
        if (generation != _printListLoadGeneration)
        {
            return;
        }

        ShowPrintList(printList);
    }

    private void ShowPrintList(SirenEntity? printList)
    {
        var previousEventId = _list?.EventId;
        _printList = printList;
        _list = printList is null ? null : SirenProperties.Read<EventPrintListProperties>(printList.Properties);
        if (_list?.EventId != previousEventId)
        {
            ShowResultsOfSelectedEvent();
        }

        CanWrite = printList?.FindAction("print-event-print") is not null;
        var selectedGroup = SelectedGroup?.Group;
        var selectedEntry = SelectedEntry;
        ReplaceAll(Groups, _list is { } list ? GroupOrder.Select(name => ToGroupItem(list, name)) : []);
        _selectedGroup = null;
        SelectedGroup = Groups.FirstOrDefault(group => group.Group == selectedGroup) ?? Groups.FirstOrDefault();
        SelectedEntry = selectedEntry is null
            ? null
            : Entries.FirstOrDefault(entry => entry.Kind == selectedEntry.Kind && entry.SubjectId == selectedEntry.SubjectId);
        foreach (var name in new[]
                 {
                     nameof(PrintListHeading), nameof(CanEdit), nameof(CanRetry), nameof(ListNote), nameof(HasListNote),
                     nameof(EntriesPlaceholder), nameof(HasEntriesPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    private async Task AddAsync()
    {
        // The screen is kept for the session and types are added on the catalog screens, so each Add reads them afresh.
        _types.Clear();
        var editor = new EventPrintEntryEditorViewModel(
            Localizer,
            Locale,
            [.. KindOrder.Select(kind => new EventPrintChoice(kind, null, Translate($"eventPrints.kind.{kind}")))],
            null,
            CurrentCopies(),
            LoadTypesAsync,
            SearchSubjectsAsync,
            SubmitEntryAsync);
        await _dialogs.ShowEntryEditorAsync(editor);
        ReportSaved(editor);
    }

    private async Task ChangeCopiesAsync()
    {
        var entry = SelectedEntry ?? throw MissingAction();
        var editor = new EventPrintEntryEditorViewModel(
            Localizer,
            Locale,
            [],
            new EventPrintSubjectChoice(entry.Kind, entry.SubjectId, entry.Name, SubjectName(entry.Name, entry.Detail)),
            CurrentCopies(),
            (_, _) => Task.FromResult<IReadOnlyList<EventPrintChoice>>([]),
            (_, _, _, _) => Task.FromResult<IReadOnlyList<EventPrintSubjectChoice>>([]),
            SubmitEntryAsync);
        await _dialogs.ShowEntryEditorAsync(editor);
        ReportSaved(editor);
    }

    private void ReportSaved(EventPrintEntryEditorViewModel editor)
    {
        if (editor.IsSaved)
        {
            StatusMessage = Translate("actions.completed");
        }
    }

    private Dictionary<(string Kind, Guid SubjectId), int> CurrentCopies() =>
        (_list?.Groups ?? [])
        .SelectMany(group => group.Entries)
        .ToDictionary(entry => (entry.Kind, entry.SubjectId), entry => entry.Copies);

    /// <summary>Saves the editor's subject and copies, and shows the list the server answers with.</summary>
    private async Task<bool> SubmitEntryAsync(EventPrintEntryEditorViewModel editor)
    {
        var subject = editor.SelectedSubject ?? throw MissingAction();
        try
        {
            var action = _printList?.FindAction("set-print-entry") ?? throw MissingAction();
            ShowPrintList(await SubmitAsync(action, JsonSerializer.SerializeToElement(
                new { kind = subject.Kind, subjectId = subject.SubjectId, copies = editor.CopyCount }, JsonOptions)));
            SelectEntry(subject.Kind, subject.SubjectId);
            return true;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            editor.ErrorMessage = Report(failure);
            return false;
        }
    }

    private void SelectEntry(string kind, Guid subjectId)
    {
        if (Groups.FirstOrDefault(group => group.Entries.Any(entry => entry.Kind == kind && entry.SubjectId == subjectId)) is { } group)
        {
            SelectedGroup = group;
            SelectedEntry = Entries.First(entry => entry.Kind == kind && entry.SubjectId == subjectId);
        }
    }

    private async Task RemoveAsync()
    {
        var entry = SelectedEntry ?? throw MissingAction();
        var action = _printList?.FindAction("remove-print-entry") ?? throw MissingAction();
        if (!await _dialogs.ConfirmAsync(new ConfirmationRequest(
                Translate("skills.confirmTitle"),
                string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.confirmRemove"), entry.Name, _list?.EventName),
                Translate("eventPrints.remove"),
                Translate("common.cancel"))))
        {
            return;
        }

        ShowPrintList(await SubmitAsync(action, JsonSerializer.SerializeToElement(
            new { kind = entry.Kind, subjectId = entry.SubjectId }, JsonOptions)));
        StatusMessage = Translate("actions.completed");
    }

    /// <summary>Loads the types of <paramref name="kind"/> that are not archived, “all types” first.</summary>
    private async Task<IReadOnlyList<EventPrintChoice>> LoadTypesAsync(EventPrintEntryEditorViewModel editor, string kind)
    {
        try
        {
            var types = await TypesAsync(kind);
            return
            [
                new EventPrintChoice(string.Empty, null, Translate("eventPrints.allTypes")),
                .. types.Where(pair => !pair.Value.IsArchived)
                    .OrderBy(pair => pair.Value.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(pair => new EventPrintChoice(string.Empty, pair.Key, pair.Value.Name))
            ];
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            editor.ErrorMessage = Report(failure);
            return [];
        }
    }

    /// <summary>
    /// Finds the subjects of <paramref name="kind"/> that are not archived, on the catalog's first result page; when there
    /// are more, the editor says so.
    /// </summary>
    private async Task<IReadOnlyList<EventPrintSubjectChoice>> SearchSubjectsAsync(
        EventPrintEntryEditorViewModel editor, string kind, Guid? typeId, string text)
    {
        try
        {
            var catalog = await CatalogAsync(kind);
            var types = await TypesAsync(kind);
            var found = kind switch
            {
                ItemKind => await GetAsync((catalog.FindAction("search-items") ?? throw MissingAction())
                    .ToQueryHref(new Dictionary<string, string?> { ["search"] = text, ["itemTypeId"] = typeId?.ToString("D") })),
                SubstanceKind => await GetAsync((catalog.FindAction("search-substances") ?? throw MissingAction())
                    .ToQueryHref(new Dictionary<string, string?> { ["search"] = text, ["substanceTypeId"] = typeId?.ToString("D") })),
                _ => await GetAsync((catalog.FindAction("search-datapads") ?? throw MissingAction())
                    .ToQueryHref(new Dictionary<string, string?> { ["search"] = text }))
            };
            var subjects = (found.Entities ?? []).Select(entity => ToSubjectChoice(kind, entity.Properties, types)).ToList();
            if (found.FindLinkHref(SirenRelations.Next) is not null)
            {
                editor.ErrorMessage = string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.moreSubjectsFound"), subjects.Count);
            }

            return subjects;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            editor.ErrorMessage = Report(failure);
            return [];
        }
    }

    private static EventPrintSubjectChoice ToSubjectChoice(
        string kind, JsonElement? properties, IReadOnlyDictionary<Guid, (string Name, bool IsArchived)> types)
    {
        switch (kind)
        {
            case ItemKind:
                var item = SirenProperties.Read<ItemProperties>(properties);
                return new EventPrintSubjectChoice(kind, item.ItemId, item.Name, SubjectName(item.Name, types.GetValueOrDefault(item.ItemTypeId).Name));
            case SubstanceKind:
                var substance = SirenProperties.Read<SubstanceProperties>(properties);
                return new EventPrintSubjectChoice(kind, substance.SubstanceId, substance.Name,
                    SubjectName(substance.Name, types.GetValueOrDefault(substance.SubstanceTypeId).Name));
            default:
                var datapad = SirenProperties.Read<DatapadSummaryProperties>(properties);
                return new EventPrintSubjectChoice(kind, datapad.DatapadId, datapad.Name, SubjectName(datapad.Name, datapad.AccessCode));
        }
    }

    private static string SubjectName(string name, string? detail) =>
        string.IsNullOrEmpty(detail) ? name : $"{name} · {detail}";

    /// <summary>The catalog collection of <paramref name="kind"/>, as the print list links it.</summary>
    private async Task<SirenEntity> CatalogAsync(string kind)
    {
        if (_catalogs.TryGetValue(kind, out var cached))
        {
            return cached;
        }

        var rel = kind switch
        {
            ItemKind => SirenRelations.Items,
            SubstanceKind => SirenRelations.Substances,
            _ => SirenRelations.Datapads
        };
        var catalog = await GetAsync(_printList?.FindLinkHref(rel) ?? throw MissingAction());
        _catalogs[kind] = catalog;
        return catalog;
    }

    /// <summary>The types of <paramref name="kind"/>, archived ones included for the names; datapads have none.</summary>
    private async Task<IReadOnlyDictionary<Guid, (string Name, bool IsArchived)>> TypesAsync(string kind)
    {
        if (_types.TryGetValue(kind, out var cached))
        {
            return cached;
        }

        IReadOnlyDictionary<Guid, (string Name, bool IsArchived)> types = kind switch
        {
            ItemKind => (await TypeCatalogAsync(kind, SirenRelations.ItemTypes))
                .Select(entity => SirenProperties.Read<ItemCatalogEntryProperties>(entity.Properties))
                .ToDictionary(type => type.Id, type => (type.Name, type.IsArchived)),
            SubstanceKind => (await TypeCatalogAsync(kind, SirenRelations.SubstanceTypes))
                .Select(entity => SirenProperties.Read<SubstanceTypeProperties>(entity.Properties))
                .ToDictionary(type => type.SubstanceTypeId, type => (type.Name, type.IsArchived)),
            _ => new Dictionary<Guid, (string Name, bool IsArchived)>()
        };
        _types[kind] = types;
        return types;
    }

    private async Task<IReadOnlyList<SirenSubEntity>> TypeCatalogAsync(string kind, string rel)
    {
        var types = await GetAsync((await CatalogAsync(kind)).FindLinkHref(rel) ?? throw MissingAction());
        if (types.FindLinkHref(SirenRelations.WithArchived) is { } withArchived)
        {
            types = await GetAsync(withArchived);
        }

        return types.Entities ?? [];
    }

    private async Task PreviewAsync()
    {
        var group = SelectedGroup ?? throw MissingAction();
        var action = _printList?.FindAction("preview-event-print") ?? throw MissingAction();
        var number = _list?.EventNumber ?? throw MissingAction();
        for (var part = 1; part <= group.PartCount; part++)
        {
            var pdf = await ApiClient.DownloadActionAsync(ApiBaseUrl, action,
                JsonSerializer.SerializeToElement(new { group = group.Group, part, fingerprint = group.Fingerprint }, JsonOptions), PdfMediaType, Locale);
            if (!await _dialogs.PreviewPdfAsync(pdf, FileName(group, number, "preview", part)))
            {
                StatusMessage = Translate("eventPrints.previewFailed");
                return;
            }
        }
    }

    /// <summary>
    /// Reloads the list, asks for a folder and prints every group in turn, with a new run. The run keeps the groups as
    /// reloaded, so each part, and a retry, is pinned to them: a list changed since is refused, not printed differently.
    /// The files of a failed run of the same event are named for discard, since the new run makes new copies.
    /// </summary>
    private async Task PrintAsync()
    {
        ShowPrintList(await GetAsync(_printList?.FindLinkHref("self") ?? throw MissingAction()));
        var list = _list ?? throw MissingAction();
        if (Groups.All(group => group.PartCount == 0))
        {
            StatusMessage = Translate("eventPrints.nothingToPrint");
            return;
        }

        if (await _dialogs.PickFolderAsync(Translate("eventPrints.chooseFolder")) is not { } folder)
        {
            return;
        }

        var runId = Guid.NewGuid();
        var stamp = Stamp();
        var earlier = FailedRun?.Groups ?? [];
        var run = new PrintRun(list.EventId, list.EventNumber, folder,
            [.. Groups.Select(group => new RunGroup(runId, stamp, group, [], EarlierFiles(earlier, group.Group)))]);
        await PrintRunAsync(run);
    }

    /// <summary>
    /// Reloads the list and prints again the groups that failed, into the same folder. A group unchanged since the run
    /// started keeps its run and file names, so parts already made are returned, not made again; a changed group prints
    /// the list as it is now with a new run and new file names, since its old parts no longer match it, and its files
    /// saved before are named for the user to discard.
    /// </summary>
    private async Task RetryAsync()
    {
        var run = FailedRun ?? throw MissingAction();
        ShowPrintList(await GetAsync(_printList?.FindLinkHref("self") ?? throw MissingAction()));
        var changedRunId = Guid.NewGuid();
        var changedStamp = Stamp();
        await PrintRunAsync(run with { Groups = [.. run.Groups.Select(failed => AsListedNow(failed, changedRunId, changedStamp))] });
    }

    private RunGroup AsListedNow(RunGroup failed, Guid changedRunId, string changedStamp) =>
        Groups.FirstOrDefault(group => group.Group == failed.Group.Group) is { } current && current.Fingerprint != failed.Group.Fingerprint
            ? new RunGroup(changedRunId, changedStamp, current, [], [.. failed.Replaced.Union(failed.Saved)])
            : failed;

    /// <summary>
    /// The files a failed run saved for <paramref name="group"/>, or named for discard: a new print makes new copies, so
    /// they are named again rather than forgotten.
    /// </summary>
    private static IReadOnlyList<string> EarlierFiles(IReadOnlyList<RunGroup> failed, string group) =>
        [.. failed.Where(runGroup => runGroup.Group.Group == group).SelectMany(runGroup => runGroup.Replaced.Union(runGroup.Saved)).Distinct()];

    private string Stamp() => _timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>Runs a print or a retry; the selected event cannot change meanwhile, so its results stay together.</summary>
    private async Task PrintingAsync(Func<Task> print)
    {
        SetPrinting(true);
        try
        {
            await print();
        }
        finally
        {
            SetPrinting(false);
        }
    }

    private void ShowResultsOfSelectedEvent()
    {
        PrintResults.Clear();
        if (_list is { } list && _results.TryGetValue(list.EventId, out var results))
        {
            foreach (var line in results)
            {
                PrintResults.Add(line);
            }
        }

        OnPropertyChanged(nameof(HasPrintResults));
    }

    private void SetPrinting(bool isPrinting)
    {
        _isPrinting = isPrinting;
        OnPropertyChanged(nameof(CanChangeEvent));
    }

    private async Task PrintRunAsync(PrintRun run)
    {
        var action = _printList?.FindAction("print-event-print") ?? throw MissingAction();
        PrintResults.Clear();
        var failed = new List<RunGroup>();
        foreach (var runGroup in run.Groups)
        {
            var (line, saved, succeeded) = await PrintGroupAsync(action, run, runGroup);
            PrintResults.Add(line);
            var replaced = runGroup.Replaced.Except(saved).ToList();
            if (replaced.Count > 0)
            {
                PrintResults.Add(string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultReplaced"), runGroup.Group.Title,
                    string.Join(", ", replaced)));
            }

            if (!succeeded)
            {
                failed.Add(runGroup with { Saved = [.. runGroup.Saved.Union(saved)], Replaced = replaced });
            }

            if (ArchivedNames(runGroup.Group) is { } archived)
            {
                PrintResults.Add(string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultArchived"), runGroup.Group.Title, archived));
            }
        }

        if (failed.Count > 0)
        {
            _failedRuns[run.EventId] = run with { Groups = [.. failed] };
        }
        else
        {
            _failedRuns.Remove(run.EventId);
        }

        _results[run.EventId] = [.. PrintResults];
        OnPropertyChanged(nameof(HasPrintResults));
        OnPropertyChanged(nameof(CanRetry));
        StatusMessage = Translate(failed.Count > 0 ? "eventPrints.printPartlyFailed" : "eventPrints.printDone");
    }

    /// <summary>Prints and saves each part of <paramref name="runGroup"/>; a failure is reported, not thrown.</summary>
    private async Task<(string Line, IReadOnlyList<string> Saved, bool Succeeded)> PrintGroupAsync(
        SirenAction action, PrintRun run, RunGroup runGroup)
    {
        var group = runGroup.Group;
        if (group.PartCount == 0)
        {
            return (string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultNothing"), group.Title), [], true);
        }

        var saved = new List<string>();
        try
        {
            for (var part = 1; part <= group.PartCount; part++)
            {
                var pdf = await ApiClient.DownloadActionAsync(ApiBaseUrl, action,
                    JsonSerializer.SerializeToElement(new { group = group.Group, part, fingerprint = group.Fingerprint, runId = runGroup.RunId }, JsonOptions),
                    PdfMediaType, Locale);
                var fileName = FileName(group, run.EventNumber, runGroup.Stamp, part);
                await run.Folder.SaveAsync(fileName, pdf);
                saved.Add(fileName);
            }

            return (string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultSaved"), group.Title, string.Join(", ", saved)), saved, true);
        }
        // No cancellation token is passed, so a TaskCanceledException can only be the HTTP client's timeout.
        catch (Exception failure) when (IsExpectedFailure(failure) || failure is IOException or UnauthorizedAccessException or TaskCanceledException)
        {
            var reason = failure switch
            {
                IOException or UnauthorizedAccessException => Translate("eventPrints.saveFailed"),
                TaskCanceledException => Translate("app.connectionError"),
                // Inside a run only Retry keeps the unchanged groups' copies; a new print would make them all again.
                ManagementApiException { ErrorCode: "errors.unknownPrintPart" } => Translate("eventPrints.listChangedDuringRun"),
                _ => Report(failure)
            };
            var line = saved.Count == 0
                ? string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultFailed"), group.Title, reason)
                : string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.resultPartlyFailed"), group.Title, string.Join(", ", saved), reason);
            return (line, saved, false);
        }
    }

    private static string? ArchivedNames(EventPrintGroupListItem group) =>
        group.Entries.Any(entry => entry.IsArchived)
            ? string.Join(", ", group.Entries.Where(entry => entry.IsArchived).Select(entry => entry.Name))
            : null;

    /// <summary>
    /// The group, the event's running number and the time, for example <c>Items-12-20261204-131600.pdf</c>; a group in
    /// more than one part adds the part number.
    /// </summary>
    private static string FileName(EventPrintGroupListItem group, int eventNumber, string stamp, int part)
    {
        var name = string.Create(CultureInfo.InvariantCulture,
            $"{char.ToUpperInvariant(group.Group[0])}{group.Group[1..]}-{eventNumber}-{stamp}");
        return group.PartCount > 1 ? string.Create(CultureInfo.InvariantCulture, $"{name}-{part}.pdf") : $"{name}.pdf";
    }

    private EventPrintGroupListItem ToGroupItem(EventPrintListProperties list, string name)
    {
        var group = list.Groups.FirstOrDefault(candidate => candidate.Group == name)
                    ?? new EventPrintGroupProperties(name, [], 0, 0, string.Empty);
        var title = Translate($"eventPrints.group.{name}");
        return new EventPrintGroupListItem(
            name,
            title,
            [.. group.Entries.Select(ToEntryItem)],
            group.PartCount,
            group.Fingerprint,
            string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.groupEntry"), title, group.Entries.Count, group.CardCount,
                group.PartCount));
    }

    private EventPrintEntryListItem ToEntryItem(EventPrintEntryProperties entry)
    {
        var text = string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.entry"), SubjectName(entry.Name, entry.Detail), entry.Copies);
        return new EventPrintEntryListItem(
            entry.Kind,
            entry.SubjectId,
            entry.Name,
            entry.Detail,
            entry.Copies,
            entry.IsArchived,
            entry.IsArchived ? $"{text} {Translate("eventPrints.archivedTag")}" : text);
    }

    /// <summary>The event as the Events screen lists it. The event list hides archived events unless asked.</summary>
    private EventPrintEventListItem ToEventItem(SirenSubEntity entity, LarpEventCollectionProperties page)
    {
        var larpEvent = SirenProperties.Read<LarpEventProperties>(entity.Properties);
        var statusTitle = page.Statuses.FirstOrDefault(status => status.Name == larpEvent.Status)?.Title ?? larpEvent.Status;
        var dates = larpEvent.FirstDate is { } first
            ? first == larpEvent.LastDate
                ? first.ToString(IsoDate, CultureInfo.InvariantCulture)
                : $"{first.ToString(IsoDate, CultureInfo.InvariantCulture)} – {larpEvent.LastDate?.ToString(IsoDate, CultureInfo.InvariantCulture)}"
            : Translate("events.noDates");
        return new EventPrintEventListItem(
            larpEvent.EventId,
            entity.FindLinkHref(SirenRelations.EventPrintList) ?? throw MissingAction(),
            $"#{larpEvent.Number} {larpEvent.Name} · {dates} ({statusTitle})");
    }

    /// <param name="Groups">The groups still to print: all of them, or those that failed.</param>
    private sealed record PrintRun(Guid EventId, int EventNumber, IEventPrintFolder Folder, IReadOnlyList<RunGroup> Groups);

    /// <summary>A group as it prints in a run, with the run identifier its print identifiers derive from.</summary>
    /// <param name="Stamp">The time the group's run started, in its file names.</param>
    /// <param name="Saved">The files this run already saved for the group.</param>
    /// <param name="Replaced">The files an earlier run saved for the group before it changed, not yet saved over.</param>
    private sealed record RunGroup(
        Guid RunId, string Stamp, EventPrintGroupListItem Group, IReadOnlyList<string> Saved, IReadOnlyList<string> Replaced);
}
