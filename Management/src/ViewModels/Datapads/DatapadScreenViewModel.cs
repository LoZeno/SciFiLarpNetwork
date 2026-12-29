using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Datapads;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.HackingLog;
using SciFiLarpNetwork.Management.ViewModels.Items;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>
/// The datapads screen: a paged, searchable datapad list, the selected datapad's details, its tree of folders and files,
/// the selected folder or file, and printing. The tree keeps the folders that were open when it is built again after a
/// change. <b>Show deleted</b> adds what was deleted, which administrators can restore. Every change happens in a modal dialog, so moving through the list or the tree never discards typed input.
/// A slower answer for an earlier list or datapad never replaces a newer one.
/// </summary>
public sealed class DatapadScreenViewModel : ScreenViewModel
{
    private const string PdfMediaType = "application/pdf";
    private const string CardsFileName = "datapad-cards.pdf";
    private const string ConcurrentChangeCode = "errors.concurrentChange";
    private const string RestoreLowersLevelCode = "errors.datapadRestoreLowersLevel";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IDatapadDialogService _dialogs;
    private readonly string _datapadsHref;
    private readonly ScreenMedia _media;
    private readonly ContentTreeState _tree = new();
    private readonly AsyncCommand _reloadDatapadsCommand;
    private readonly AsyncCommand _reloadDetailsCommand;
    private readonly AsyncCommand _loadNodeCommand;
    private SirenEntity? _collection;
    private SirenEntity? _datapad;
    private DatapadProperties? _details;
    private DatapadFileDetailsProperties? _fileDetails;
    private SirenEntity? _file;
    private ContentTreeEntry[] _entries = [];
    private Dictionary<Guid, string> _fileHrefs = [];
    private Dictionary<Guid, (DeletedDatapadItemProperties Item, bool CanRestore)> _deleted = [];
    private DatapadListItem? _selectedDatapad;
    private ContentTreeSortChoice? _selectedSort;
    private ContentTreeNode? _selectedNode;
    private ItemCopyListItem? _selectedCopy;
    private ItemPrintListItem? _selectedPrint;
    private ItemCopyListItem[] _allCopies = [];
    private Guid? _printToSelect;
    private Guid? _nodeToSelect;
    private string _search = string.Empty;
    private string _copiesPerDatapadText = "1";
    private bool _showArchived;
    private bool _showDeleted;

    // Clearing a list makes its control clear the selection; that must not count as the user choosing nothing.
    private bool _isRefreshingLists;
    private int _listGeneration;
    private int _detailsGeneration;
    private int _nodeGeneration;
    private (Guid PrintId, Guid[] DatapadIds, int Copies)? _unansweredPrint;

    public DatapadScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IDatapadDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string datapadsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _datapadsHref = datapadsHref;
        _media = new ScreenMedia(apiClient, localizer, dialogs, apiBaseUrl, "datapads");
        _reloadDatapadsCommand = new AsyncCommand(() => RunAsync(() => LoadDatapadsCoreAsync(null)), HandleUnexpectedFailure);
        _reloadDetailsCommand = new AsyncCommand(() => RunAsync(LoadDetailsCoreAsync), HandleUnexpectedFailure);
        _loadNodeCommand = new AsyncCommand(() => RunAsync(LoadNodeCoreAsync), HandleUnexpectedFailure);
        SearchCommand = new AsyncCommand(() => RunAsync(() => LoadDatapadsCoreAsync(null)), HandleUnexpectedFailure, () => !IsBusy);
        PreviousCommand = new AsyncCommand(
            () => RunAsync(() => LoadDatapadsCoreAsync(_collection?.FindLinkHref(SirenRelations.Previous))),
            HandleUnexpectedFailure,
            () => !IsBusy && _collection?.FindLinkHref(SirenRelations.Previous) is not null);
        NextCommand = new AsyncCommand(
            () => RunAsync(() => LoadDatapadsCoreAsync(_collection?.FindLinkHref(SirenRelations.Next))),
            HandleUnexpectedFailure,
            () => !IsBusy && _collection?.FindLinkHref(SirenRelations.Next) is not null);
        NewCommand = new AsyncCommand(() => RunAsync(CreateDatapadAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        EditCommand = new AsyncCommand(() => RunAsync(EditDatapadAsync), HandleUnexpectedFailure,
            () => CanUseDatapadAction("update-datapad"));
        ToggleArchivedCommand = new AsyncCommand(() => RunAsync(ToggleArchivedAsync), HandleUnexpectedFailure,
            () => CanUseDatapadAction(_details is { IsArchived: true } ? "unarchive-datapad" : "archive-datapad"));
        AddFolderCommand = new AsyncCommand(() => RunAsync(AddFolderAsync), HandleUnexpectedFailure,
            () => CanUseDatapadAction("add-datapad-folder"));
        AddFileCommand = new AsyncCommand(() => RunAsync(AddFileAsync), HandleUnexpectedFailure,
            () => CanUseDatapadAction("add-datapad-file"));
        EditNodeCommand = new AsyncCommand(() => RunAsync(EditNodeAsync), HandleUnexpectedFailure,
            () => CanChangeNode("edit-datapad-folder", "edit-datapad-file"));
        RemoveNodeCommand = new AsyncCommand(() => RunAsync(RemoveNodeAsync), HandleUnexpectedFailure,
            () => CanChangeNode("remove-datapad-folder", "remove-datapad-file"));
        RestoreNodeCommand = new AsyncCommand(() => RunAsync(RestoreNodeAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedDatapads.Count <= 1 && CanRestoreNode);
        OpenMediaLibraryCommand = new AsyncCommand(() => RunAsync(OpenMediaLibraryAsync), HandleUnexpectedFailure,
            () => !IsBusy && _collection?.FindLinkHref(SirenRelations.Media) is not null);
        PreviewCommand = new AsyncCommand(() => RunAsync(PreviewAsync), HandleUnexpectedFailure, () => CanPrint("preview-datapad-cards"));
        PrintCommand = new AsyncCommand(() => RunAsync(PrintAsync), HandleUnexpectedFailure, () => CanPrint("print-datapad-cards"));
        ReprintCommand = new AsyncCommand(() => RunAsync(ReprintAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedCopies.Count > 0 && _collection?.FindAction("reprint-datapad-cards") is not null);
        ReprintPrintCommand = new AsyncCommand(() => RunAsync(ReprintSelectedPrintAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedPrint is not null && _collection?.FindAction("reprint-datapad-print") is not null);
        ToggleCopyActiveCommand = new AsyncCommand(() => RunAsync(ToggleCopyActiveAsync), HandleUnexpectedFailure,
            () => CanWrite && !IsBusy && SelectedCopy is not null && SelectedCopies.Count <= 1);
        ShowInHackingLogCommand = new AsyncCommand(ShowInHackingLogAsync, HandleUnexpectedFailure,
            () => !IsBusy && _datapad?.FindLinkHref(SirenRelations.HackingLog) is not null);
        SortChoices.Add(new ContentTreeSortChoice(ContentTreeSort.Name, Translate("datapads.sortByName")));
        SortChoices.Add(new ContentTreeSortChoice(ContentTreeSort.CreatedAt, Translate("datapads.sortByCreation")));
        _selectedSort = SortChoices[0];
        SelectedDatapads.CollectionChanged += (_, _) => NotifyCommandsChanged();
        SelectedCopies.CollectionChanged += (_, _) => NotifyCommandsChanged();
    }

    /// <summary>Asks the window to open the hacking log with the entries of the selected datapad.</summary>
    public event EventHandler<HackingLogDatapad>? HackingLogRequested;

    public AsyncCommand SearchCommand { get; }

    public AsyncCommand PreviousCommand { get; }

    public AsyncCommand NextCommand { get; }

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public AsyncCommand AddFolderCommand { get; }

    public AsyncCommand AddFileCommand { get; }

    /// <summary>Edits or moves the selected folder or file.</summary>
    public AsyncCommand EditNodeCommand { get; }

    /// <summary>Removes the selected file, or the selected folder when it is empty.</summary>
    public AsyncCommand RemoveNodeCommand { get; }

    /// <summary>Brings the selected deleted folder or file back.</summary>
    public AsyncCommand RestoreNodeCommand { get; }

    public AsyncCommand OpenMediaLibraryCommand { get; }

    public AsyncCommand PreviewCommand { get; }

    public AsyncCommand PrintCommand { get; }

    public AsyncCommand ReprintCommand { get; }

    /// <summary>Reprints every copy of the selected print.</summary>
    public AsyncCommand ReprintPrintCommand { get; }

    public AsyncCommand ToggleCopyActiveCommand { get; }

    public AsyncCommand ShowInHackingLogCommand { get; }

    public ObservableCollection<DatapadListItem> Datapads { get; } = [];

    /// <summary>The datapads whose cards are printed, kept in step with the list's selection.</summary>
    public ObservableCollection<DatapadListItem> SelectedDatapads { get; } = [];

    /// <summary>The top of the selected datapad's tree; each node holds its children.</summary>
    public ObservableCollection<ContentTreeNode> TreeRoots { get; } = [];

    public ObservableCollection<ContentTreeSortChoice> SortChoices { get; } = [];

    /// <summary>The datapad's prints, newest first.</summary>
    public ObservableCollection<ItemPrintListItem> Prints { get; } = [];

    /// <summary>The copies of the selected print.</summary>
    public ObservableCollection<ItemCopyListItem> Copies { get; } = [];

    /// <summary>The copies to reprint, kept in step with the copy list's selection.</summary>
    public ObservableCollection<ItemCopyListItem> SelectedCopies { get; } = [];

    public DatapadListItem? SelectedDatapad
    {
        get => _selectedDatapad;
        set
        {
            if (_selectedDatapad == value || _isRefreshingLists)
            {
                return;
            }

            var changed = _selectedDatapad?.DatapadId != value?.DatapadId;
            _selectedDatapad = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleArchivedLabel));
            NotifyCommandsChanged();
            if (changed)
            {
                _tree.Reset();
                _reloadDetailsCommand.Execute(null);
            }
        }
    }

    /// <summary>Changing the order builds the tree again; the open folders and the selection stay.</summary>
    public ContentTreeSortChoice? SelectedSort
    {
        get => _selectedSort;
        set
        {
            if (_selectedSort == value || value is null)
            {
                return;
            }

            _selectedSort = value;
            OnPropertyChanged();
            RebuildTree(SelectedNode?.Id);
        }
    }

    public ContentTreeNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (_selectedNode == value || _isRefreshingLists)
            {
                return;
            }

            var changed = _selectedNode?.Id != value?.Id;
            _selectedNode = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
            if (changed)
            {
                _loadNodeCommand.Execute(null);
            }
        }
    }

    public ItemPrintListItem? SelectedPrint
    {
        get => _selectedPrint;
        set
        {
            if (_selectedPrint == value)
            {
                return;
            }

            _selectedPrint = value;
            OnPropertyChanged();
            ShowCopiesOfSelectedPrint(null);
            NotifyCommandsChanged();
        }
    }

    public ItemCopyListItem? SelectedCopy
    {
        get => _selectedCopy;
        set
        {
            if (_selectedCopy == value)
            {
                return;
            }

            _selectedCopy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleCopyActiveLabel));
            NotifyCommandsChanged();
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            if (_search == value)
            {
                return;
            }

            _search = value;
            OnPropertyChanged();
        }
    }

    public string CopiesPerDatapadText
    {
        get => _copiesPerDatapadText;
        set
        {
            if (_copiesPerDatapadText == value)
            {
                return;
            }

            _copiesPerDatapadText = value;
            OnPropertyChanged();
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
            _reloadDatapadsCommand.Execute(null);
        }
    }

    /// <summary>Whether the tree also shows the deleted folders and files.</summary>
    public bool ShowDeleted
    {
        get => _showDeleted;
        set
        {
            if (_showDeleted == value)
            {
                return;
            }

            _showDeleted = value;
            OnPropertyChanged();
            _reloadDetailsCommand.Execute(null);
        }
    }

    public bool HasDetails => _details is not null;

    public string DetailName => _details?.Name ?? string.Empty;

    public string DetailDescription => _details?.Description ?? string.Empty;

    public string DetailAccessCode => _details?.AccessCode ?? string.Empty;

    public string DetailHackingDifficulty => _details?.HackingDifficulty.ToString(CultureInfo.CurrentCulture) ?? string.Empty;

    /// <summary>What players can do with the selected datapad.</summary>
    public string DetailAccessText => _details is { } details
        ? Translate(details.IsReadWrite ? "datapads.readWrite" : "datapads.readOnly")
        : string.Empty;

    public bool HasTree => TreeRoots.Count > 0;

    public string? TreePlaceholder => HasDetails && !HasTree ? Translate("datapads.emptyTree") : null;

    public bool HasTreePlaceholder => TreePlaceholder is not null;

    public bool HasNode => SelectedNode is not null;

    public string NodeName => SelectedNode?.Entry.Name ?? string.Empty;

    /// <summary>The selected item's own level and the level the folders above open at.</summary>
    public string NodeLevelText => SelectedNode is { } node && Levels(node.Id) is { } levels
        ? string.Format(CultureInfo.CurrentCulture, Translate("datapads.levelText"), levels.Own, levels.Inherited)
        : SelectedDeleted is { } deleted
            ? $"{Translate("datapads.encryptionLevel")}: {deleted.Item.EncryptionLevel}"
            : string.Empty;

    public bool IsNodeDeleted => SelectedDeleted is not null;

    /// <summary>Who deleted the selected item, and when.</summary>
    public string NodeDeletedText => SelectedDeleted is { } deleted ? DeletedText(deleted.Item) : string.Empty;

    public bool CanRestoreNode => CanWrite && SelectedDeleted is { CanRestore: true };

    /// <summary>Whether the selected item needs its own hack: its level is higher than the level above it.</summary>
    public bool IsNodeGate => SelectedNode is { } node && Levels(node.Id) is { IsGate: true };

    public string NodeGateText => Translate("datapads.gateText");

    /// <summary>The selected file as players will read it; empty for a folder.</summary>
    public IReadOnlyList<ContentBlock> NodePreview { get; private set; } = [];

    public bool HasNodePreview => SelectedNode is { IsFolder: false } && _fileDetails is not null;

    public string DatapadsHeading => Translate("datapads.datapads");

    public string DetailsHeading => Translate("datapads.details");

    public string TreeHeading => Translate("datapads.tree");

    public string NodeHeading => Translate("datapads.selectedItem");

    public string CopiesHeading => Translate("datapads.copies");

    public string PrintsHeading => Translate("datapads.prints");

    public string SearchLabel => Translate("datapads.search");

    public string ShowArchivedLabel => Translate("datapads.includeArchived");

    public string ShowDeletedLabel => Translate("datapads.showDeleted");

    public string RestoreNodeLabel => Translate("datapads.restore");

    public string AccessLabel => Translate("datapads.access");

    public string SortLabel => Translate("datapads.sort");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string NewLabel => Translate("datapads.new");

    public string EditLabel => Translate("skills.edit");

    public string ToggleArchivedLabel => Translate(SelectedDatapad is { IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string AddFolderLabel => Translate("datapads.addFolder");

    public string AddFileLabel => Translate("datapads.addFile");

    public string EditNodeLabel => Translate("datapads.editItem");

    public string RemoveNodeLabel => Translate("datapads.removeItem");

    public string MediaLibraryLabel => Translate("media.library");

    public string CopiesPerDatapadLabel => Translate("datapads.copiesPerDatapad");

    public string PreviewLabel => Translate("datapads.previewCards");

    public string PrintLabel => Translate("datapads.printCards");

    public string ReprintLabel => Translate("datapads.reprint");

    public string ReprintPrintLabel => Translate("datapads.reprintPrint");

    public string ToggleCopyActiveLabel =>
        Translate(SelectedCopy is { IsActive: false } ? "datapads.reactivateCopy" : "datapads.deactivateCopy");

    public string AccessCodeLabel => Translate("datapads.accessCode");

    public string HackingDifficultyLabel => Translate("datapads.hackingDifficulty");

    public string DescriptionLabel => Translate("datapads.description");

    public string ShowInHackingLogLabel => Translate("hackingLog.showDatapad");

    public string PageText { get; private set; } = string.Empty;

    private (DeletedDatapadItemProperties Item, bool CanRestore)? SelectedDeleted =>
        SelectedNode is { } node && _deleted.TryGetValue(node.Id, out var deleted) ? deleted : null;

    public string? DatapadsPlaceholder => Datapads.Count == 0 ? Translate("common.noResults") : null;

    public bool HasDatapadsPlaceholder => DatapadsPlaceholder is not null;

    public string? DetailsPlaceholder => HasDetails ? null : Translate("datapads.selectDatapad");

    public bool HasDetailsPlaceholder => DetailsPlaceholder is not null;

    public string? NodePlaceholder => HasDetails && !HasNode ? Translate("datapads.selectItem") : null;

    public bool HasNodePlaceholder => NodePlaceholder is not null;

    public override Task LoadAsync() => RunAsync(() => LoadDatapadsCoreAsync(null));

    private protected override void OnLocaleChanged()
    {
        var sort = SelectedSort?.Sort ?? ContentTreeSort.Name;
        ReplaceAll(SortChoices,
        [
            new ContentTreeSortChoice(ContentTreeSort.Name, Translate("datapads.sortByName")),
            new ContentTreeSortChoice(ContentTreeSort.CreatedAt, Translate("datapads.sortByCreation"))
        ]);
        _selectedSort = SortChoices.First(choice => choice.Sort == sort);
        OnPropertyChanged(nameof(SelectedSort));
        foreach (var property in typeof(DatapadScreenViewModel).GetProperties().Where(property =>
                     property.Name.EndsWith("Label", StringComparison.Ordinal)
                     || property.Name.EndsWith("Heading", StringComparison.Ordinal)
                     || property.Name.EndsWith("Text", StringComparison.Ordinal)
                     || property.Name.EndsWith("Placeholder", StringComparison.Ordinal)))
        {
            OnPropertyChanged(property.Name);
        }

        _reloadDatapadsCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     SearchCommand, PreviousCommand, NextCommand, NewCommand, EditCommand, ToggleArchivedCommand, AddFolderCommand,
                     AddFileCommand, EditNodeCommand, RemoveNodeCommand, RestoreNodeCommand, OpenMediaLibraryCommand, PreviewCommand, PrintCommand,
                     ReprintCommand, ReprintPrintCommand, ToggleCopyActiveCommand, ShowInHackingLogCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Loads <paramref name="href"/>, or the first page matching the current search text and archive switch.</summary>
    private async Task LoadDatapadsCoreAsync(string? href)
    {
        var generation = ++_listGeneration;
        var collection = await GetAsync(href ?? _datapadsHref);
        if (href is null && (!string.IsNullOrWhiteSpace(Search) || ShowArchived))
        {
            var search = collection.FindAction("search-datapads") ?? throw MissingAction();
            collection = await GetAsync(search.ToQueryHref(new Dictionary<string, string?>
            {
                ["search"] = Search,
                ["includeArchived"] = ShowArchived ? "true" : null
            }));
        }

        if (generation != _listGeneration)
        {
            return;
        }

        _collection = collection;
        IsLoaded = true;
        CanWrite = collection.FindAction("create-datapad") is not null;
        var page = SirenProperties.Read<DatapadCollectionProperties>(collection.Properties);
        PageText = string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);
        OnPropertyChanged(nameof(PageText));
        var selectedId = SelectedDatapad?.DatapadId;
        _isRefreshingLists = true;
        try
        {
            ReplaceAll(Datapads, (collection.Entities ?? []).Select(ToListItem));
        }
        finally
        {
            _isRefreshingLists = false;
        }

        _selectedDatapad = Datapads.FirstOrDefault(datapad => datapad.DatapadId == selectedId);
        OnPropertyChanged(nameof(SelectedDatapad));
        OnPropertyChanged(nameof(ToggleArchivedLabel));
        KeepOnlySelectedDatapadForPrinting();
        OnPropertyChanged(nameof(DatapadsPlaceholder));
        OnPropertyChanged(nameof(HasDatapadsPlaceholder));
        NotifyCommandsChanged();
        await LoadDetailsCoreAsync();
    }

    /// <summary>Loads the selected datapad, its tree and its copies; clears them when nothing is selected.</summary>
    private async Task LoadDetailsCoreAsync()
    {
        var generation = ++_detailsGeneration;
        SirenEntity? datapad = null;
        SirenEntity? copies = null;
        SirenEntity? deleted = null;
        if (SelectedDatapad is { } selected)
        {
            datapad = await GetAsync(selected.Href);
            copies = await GetAsync(datapad.FindLinkHref(SirenRelations.DatapadCopies) ?? throw MissingAction());
            deleted = ShowDeleted ? await GetDeletedItemsAsync(datapad) : null;
        }

        if (generation != _detailsGeneration)
        {
            return;
        }

        ShowDatapad(datapad, deleted);
        ShowPrints(copies);
        await LoadNodeCoreAsync();
    }

    private Task ShowInHackingLogAsync()
    {
        if (_details is { } details && _datapad?.FindLinkHref(SirenRelations.HackingLog) is { } href)
        {
            HackingLogRequested?.Invoke(this, new HackingLogDatapad(details.DatapadId, details.Name, href));
        }

        return Task.CompletedTask;
    }

    private Task<SirenEntity> GetDeletedItemsAsync(SirenEntity datapad) =>
        GetAsync(datapad.FindLinkHref(SirenRelations.DeletedDatapadItems) ?? throw MissingAction());

    private void ShowDatapad(SirenEntity? datapad, SirenEntity? deletedItems)
    {
        _datapad = datapad;
        _details = datapad is null ? null : SirenProperties.Read<DatapadProperties>(datapad.Properties);
        _fileHrefs = (datapad?.Entities ?? [])
            .Where(entity => entity.Href is not null && entity.Rel?.Contains(SirenRelations.DatapadFile) == true)
            .ToDictionary(entity => SirenProperties.Read<DatapadFileProperties>(entity.Properties).FileId, entity => entity.Href!);

        // An item restored between the two answers is in both, and is shown once, as it is now.
        var present = (_details?.Folders ?? []).Select(folder => folder.FolderId)
            .Concat((_details?.Files ?? []).Select(file => file.FileId))
            .ToHashSet();
        _deleted = (deletedItems?.Entities ?? [])
            .Select(entity => (Item: SirenProperties.Read<DeletedDatapadItemProperties>(entity.Properties),
                CanRestore: entity.FindAction("restore-datapad-item") is not null))
            .Where(deleted => !present.Contains(deleted.Item.ItemId))
            .ToDictionary(deleted => deleted.Item.ItemId);
        _entries = _details is { } details
            ?
            [
                .. details.Folders.Select(folder => new ContentTreeEntry(folder.FolderId, true, folder.ParentFolderId, folder.Name,
                    folder.CreatedAtUtc, TreeName(folder.Name, folder.EncryptionLevel, folder.IsGate))),
                .. details.Files.Select(file => new ContentTreeEntry(file.FileId, false, file.ParentFolderId, file.Title,
                    file.CreatedAtUtc, TreeName(file.Title, file.EncryptionLevel, file.IsGate))),
                .. _deleted.Values.Select(deleted => new ContentTreeEntry(deleted.Item.ItemId, deleted.Item.IsFolder,
                    deleted.Item.ParentFolderId, deleted.Item.Name, deleted.Item.CreatedAtUtc,
                    $"{TreeName(deleted.Item.Name, deleted.Item.EncryptionLevel, false)} — {DeletedText(deleted.Item)}", IsDeleted: true))
            ]
            : [];
        var selectedId = _nodeToSelect ?? SelectedNode?.Id;
        if (_nodeToSelect is { } revealed)
        {
            _tree.Reveal(_entries, _entries.FirstOrDefault(entry => entry.Id == revealed)?.ParentId);
        }

        _nodeToSelect = null;
        RebuildTree(selectedId);
        foreach (var name in new[]
                 {
                     nameof(HasDetails), nameof(DetailName), nameof(DetailDescription), nameof(DetailAccessCode),
                     nameof(DetailHackingDifficulty), nameof(DetailAccessText), nameof(DetailsPlaceholder), nameof(HasDetailsPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    /// <summary>Builds the tree again from the loaded datapad, selecting <paramref name="selectedId"/> when it still exists.</summary>
    private void RebuildTree(Guid? selectedId)
    {
        _isRefreshingLists = true;
        try
        {
            ReplaceAll(TreeRoots, _tree.Build(_entries, SelectedSort?.Sort ?? ContentTreeSort.Name));
        }
        finally
        {
            _isRefreshingLists = false;
        }

        _selectedNode = selectedId is { } id ? FindNode(id) : null;
        OnPropertyChanged(nameof(SelectedNode));
        foreach (var name in new[]
                 {
                     nameof(HasTree), nameof(TreePlaceholder), nameof(HasTreePlaceholder), nameof(HasNode), nameof(NodeName),
                     nameof(NodeLevelText), nameof(IsNodeGate), nameof(IsNodeDeleted), nameof(NodeDeletedText), nameof(CanRestoreNode),
                     nameof(NodePlaceholder), nameof(HasNodePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    /// <summary>Walks the tree with a loop, so a very deep tree cannot exhaust the stack.</summary>
    private ContentTreeNode? FindNode(Guid id)
    {
        var pending = new Stack<ContentTreeNode>(TreeRoots);
        while (pending.TryPop(out var node))
        {
            if (node.Id == id)
            {
                return node;
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }

        return null;
    }

    /// <summary>Loads the selected file's text and media; a folder needs nothing more than the tree holds.</summary>
    private async Task LoadNodeCoreAsync()
    {
        var generation = ++_nodeGeneration;
        SirenEntity? file = null;
        if (SelectedNode is { IsFolder: false } node && _fileHrefs.TryGetValue(node.Id, out var href))
        {
            file = await GetAsync(href);
        }

        if (generation != _nodeGeneration)
        {
            return;
        }

        _file = file;
        _fileDetails = file is null ? null : SirenProperties.Read<DatapadFileDetailsProperties>(file.Properties);
        if (file is not null)
        {
            _media.Remember(file);
        }

        RefreshNode();
        if (_fileDetails is { } details && await _media.LoadPicturesAsync(details.Media.Select(media => media.MediaId), Locale))
        {
            RefreshNode();
        }
    }

    private void RefreshNode()
    {
        NodePreview = _fileDetails is { } details ? _media.Preview(details.Body, Translate) : [];
        foreach (var name in new[]
                 {
                     nameof(HasNode), nameof(NodeName), nameof(NodeLevelText), nameof(IsNodeGate), nameof(IsNodeDeleted),
                     nameof(NodeDeletedText), nameof(CanRestoreNode), nameof(NodePreview),
                     nameof(HasNodePreview), nameof(NodePlaceholder), nameof(HasNodePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    /// <summary>
    /// Groups the copies by print, in the server's order (newest print first). Selects the print just made, else keeps
    /// the selected print and copy when they still exist, else selects the newest print.
    /// </summary>
    private void ShowPrints(SirenEntity? copies)
    {
        var properties = (copies?.Entities ?? []).Select(entity => SirenProperties.Read<DatapadCopyProperties>(entity.Properties))
            .ToArray();
        _allCopies = [.. properties.Select(ToCopyItem)];
        var selectedPrintId = _printToSelect ?? SelectedPrint?.PrintId;
        _printToSelect = null;
        var selectedCopyId = SelectedCopy?.CopyId;
        ReplaceAll(Prints, properties.GroupBy(copy => copy.PrintId).Select(ToPrintItem));
        _selectedPrint = Prints.FirstOrDefault(print => print.PrintId == selectedPrintId) ?? Prints.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedPrint));
        ShowCopiesOfSelectedPrint(selectedCopyId);
    }

    private void ShowCopiesOfSelectedPrint(Guid? selectedCopyId)
    {
        ReplaceAll(Copies, _allCopies.Where(copy => copy.PrintId == SelectedPrint?.PrintId));
        SelectedCopy = Copies.FirstOrDefault(copy => copy.CopyId == selectedCopyId);
        SelectedCopies.Clear();
        if (SelectedCopy is { } restored)
        {
            SelectedCopies.Add(restored);
        }
    }

    private async Task CreateDatapadAsync()
    {
        var action = (_collection ?? throw MissingAction()).FindAction("create-datapad") ?? throw MissingAction();
        SirenEntity? saved = null;
        var editor = new DatapadEditorViewModel(Localizer, Locale, "datapads.newDatapad", Limits(), null,
            async editor => (saved = await SaveAsync(editor, action, editor.CreateBody(), editor.IsEdit, null, editor.BaseOn)) is not null);
        await _dialogs.ShowDatapadEditorAsync(editor);
        if (editor.IsSaved && saved is not null)
        {
            Search = string.Empty;
            await LoadDatapadsCoreAsync(null);
            SelectSaved(saved);
            StatusMessage = Translate("actions.completed");
        }
    }

    private async Task EditDatapadAsync()
    {
        var datapad = await GetAsync(SelectedDatapad?.Href ?? throw MissingAction());
        var details = SirenProperties.Read<DatapadProperties>(datapad.Properties);
        var action = datapad.FindAction("update-datapad") ?? throw MissingAction();
        var href = datapad.FindLinkHref("self") ?? throw MissingAction();
        var editor = new DatapadEditorViewModel(Localizer, Locale, "datapads.editDatapad", Limits(), details.Version,
            async editor => await SaveAsync(editor, action, editor.CreateBody(), editor.IsEdit,
                async () => SirenProperties.Read<DatapadProperties>((await GetAsync(href)).Properties).Version, editor.BaseOn) is not null)
        {
            Name = details.Name,
            Description = details.Description ?? string.Empty,
            AccessCode = details.AccessCode,
            HackingDifficulty = details.HackingDifficulty,
            IsReadWrite = details.IsReadWrite
        };
        await _dialogs.ShowDatapadEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved);
    }

    private async Task ToggleArchivedAsync()
    {
        var datapad = SelectedDatapad ?? throw MissingAction();
        var resource = await GetAsync(datapad.Href);
        var action = resource.FindAction(datapad.IsArchived ? "unarchive-datapad" : "archive-datapad") ?? throw MissingAction();
        if (await ConfirmAsync(datapad.IsArchived ? "datapads.confirmUnarchive" : "datapads.confirmArchive",
                datapad.IsArchived ? "skills.unarchive" : "skills.archive", datapad.Name))
        {
            await SubmitAsync(action, null);
            await LoadDatapadsCoreAsync(_collection?.FindLinkHref("self"));
            StatusMessage = Translate("actions.completed");
        }
    }

    private async Task AddFolderAsync()
    {
        var action = (_datapad ?? throw MissingAction()).FindAction("add-datapad-folder") ?? throw MissingAction();
        var editor = new DatapadFolderEditorViewModel(Localizer, Locale, "datapads.addFolder", Limits(), FolderChoices(null), null,
            editor => SaveNodeAsync(editor, action, editor.CreateBody(), editor.IsEdit, null, editor.BaseOn));
        editor.PlaceIn(TargetFolderId());
        await _dialogs.ShowFolderEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved, editor.FolderId);
    }

    private async Task AddFileAsync()
    {
        var action = (_datapad ?? throw MissingAction()).FindAction("add-datapad-file") ?? throw MissingAction();
        var editor = NewFileEditor("datapads.addFile", null, FolderChoices(null),
            editor => SaveNodeAsync(editor, action, editor.CreateBody(), editor.IsEdit, null, editor.BaseOn));
        editor.PlaceIn(TargetFolderId());
        await _dialogs.ShowFileEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved, editor.FileId);
    }

    private Task EditNodeAsync() => SelectedNode is { IsFolder: true } ? EditFolderAsync() : EditFileAsync();

    private async Task EditFolderAsync()
    {
        var node = SelectedNode ?? throw MissingAction();
        var folder = Folder(node.Id) ?? throw MissingAction();
        var action = FolderAction(node.Id, "edit-datapad-folder");
        var editor = new DatapadFolderEditorViewModel(Localizer, Locale, "datapads.editFolder", Limits(), FolderChoices(node.Id),
            folder.Version,
            editor => SaveNodeAsync(editor, action, editor.CreateBody(), editor.IsEdit, () => LatestFolderVersionAsync(node.Id),
                editor.BaseOn))
        {
            Name = folder.Name,
            EncryptionLevel = folder.EncryptionLevel
        };
        editor.PlaceIn(folder.ParentFolderId);
        await _dialogs.ShowFolderEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved, node.Id);
    }

    private async Task EditFileAsync()
    {
        var node = SelectedNode ?? throw MissingAction();
        var file = await GetAsync(_fileHrefs.GetValueOrDefault(node.Id) ?? throw MissingAction());
        var details = SirenProperties.Read<DatapadFileDetailsProperties>(file.Properties);
        _media.Remember(file);
        var action = file.FindAction("edit-datapad-file") ?? throw MissingAction();
        var href = file.FindLinkHref("self") ?? throw MissingAction();
        var folders = await CurrentFoldersAsync();
        var editor = NewFileEditor("datapads.editFile", details.File.Version, FolderChoices(null, folders),
            editor => SaveNodeAsync(editor, action, editor.CreateBody(), editor.IsEdit,
                async () => SirenProperties.Read<DatapadFileDetailsProperties>((await GetAsync(href)).Properties).File.Version,
                editor.BaseOn));
        editor.Name = details.File.Title;
        editor.EncryptionLevel = details.File.EncryptionLevel;
        editor.BodyEditor.Body = details.Body;
        editor.PlaceIn(details.File.ParentFolderId);
        await _dialogs.ShowFileEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved, node.Id);
    }

    private DatapadFileEditorViewModel NewFileEditor(string titleKey, long? version, DatapadFolderChoice[] parents,
        Func<DatapadFileEditorViewModel, Task<bool>> submit) =>
        new(Localizer, Locale, titleKey, Limits(), parents, version, () => _media.ChooseAsync(MediaHref, Locale), _media.Find,
            ids => _media.LoadPicturesAsync(ids, Locale), submit);

    /// <summary>
    /// The datapad's folders as stored now. A file edit reads them after the file, so the folder the file is in is always
    /// offered, even when someone else made it or moved the file there after this screen loaded the tree.
    /// </summary>
    private async Task<IReadOnlyList<DatapadFolderProperties>> CurrentFoldersAsync()
    {
        var datapad = await GetAsync((_datapad ?? throw MissingAction()).FindLinkHref("self") ?? throw MissingAction());
        return SirenProperties.Read<DatapadProperties>(datapad.Properties).Folders;
    }

    /// <summary>A folder must be empty to be removed; the server says so when it is not.</summary>
    private async Task RemoveNodeAsync()
    {
        var node = SelectedNode ?? throw MissingAction();
        SirenAction action;
        long version;
        if (node.IsFolder)
        {
            action = FolderAction(node.Id, "remove-datapad-folder");
            version = Folder(node.Id)?.Version ?? throw MissingAction();
        }
        else
        {
            var file = await GetAsync(_fileHrefs.GetValueOrDefault(node.Id) ?? throw MissingAction());
            action = file.FindAction("remove-datapad-file") ?? throw MissingAction();
            version = SirenProperties.Read<DatapadFileDetailsProperties>(file.Properties).File.Version;
        }

        if (await ConfirmAsync(node.IsFolder ? "datapads.confirmRemoveFolder" : "datapads.confirmRemoveFile", "datapads.removeItem",
                node.Entry.Name))
        {
            await SubmitAsync(action, JsonSerializer.SerializeToElement(new { version }, JsonOptions));
            await ReloadAfterChangeAsync(true);
        }
    }

    /// <summary>
    /// Restores the selected deleted item after a question. When it would be less protected than it was, the question
    /// shows both levels; when that changes before the answer is sent, the server refuses and the question is asked again
    /// with the levels as they are now.
    /// </summary>
    private async Task RestoreNodeAsync()
    {
        var datapad = _datapad ?? throw MissingAction();
        var id = (SelectedNode ?? throw MissingAction()).Id;
        while (true)
        {
            var entity = ((await GetDeletedItemsAsync(datapad)).Entities ?? []).FirstOrDefault(candidate =>
                SirenProperties.Read<DeletedDatapadItemProperties>(candidate.Properties).ItemId == id);
            if (entity is null)
            {
                await ReportAndReloadAsync(Localizer.TranslateApiError(ConcurrentChangeCode, Locale), LoadDetailsCoreAsync,
                    "common.detailsNotReloaded");
                return;
            }

            var item = SirenProperties.Read<DeletedDatapadItemProperties>(entity.Properties);
            var action = entity.FindAction("restore-datapad-item") ?? throw MissingAction();
            if (!await ConfirmRestoreAsync(item))
            {
                return;
            }

            var body = new { version = item.Version, confirmedLevel = item.RestoreLowersLevel ? item.RestoredEffectiveLevel : (int?)null };
            SirenEntity restored;
            try
            {
                restored = await SubmitAsync(action, JsonSerializer.SerializeToElement(body, JsonOptions));
            }
            catch (ManagementApiException refusal) when (refusal.ErrorCode == RestoreLowersLevelCode)
            {
                continue;
            }

            _nodeToSelect = id;
            await ReportAndReloadAsync(
                string.Format(CultureInfo.CurrentCulture, Translate("datapads.restored"), RestoredName(restored, id) ?? item.Name),
                LoadDetailsCoreAsync, "common.detailsNotReloaded");
            return;
        }
    }

    private Task<bool> ConfirmRestoreAsync(DeletedDatapadItemProperties item) =>
        _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture,
                Translate(item.RestoreLowersLevel ? "datapads.restoreLowersLevel" : "datapads.restoreConfirmation"),
                item.Name, item.DeletedEffectiveLevel, item.RestoredEffectiveLevel),
            Translate("datapads.restore"),
            Translate("common.cancel")));

    /// <summary>The name it came back with, which has a number when its old name was used meanwhile.</summary>
    private static string? RestoredName(SirenEntity datapad, Guid itemId)
    {
        var details = SirenProperties.Read<DatapadProperties>(datapad.Properties);
        return details.Folders.FirstOrDefault(folder => folder.FolderId == itemId)?.Name
               ?? details.Files.FirstOrDefault(file => file.FileId == itemId)?.Title;
    }

    /// <summary>
    /// Saves a dialog's change and returns the answer. When someone else saved the same thing first, the dialog keeps the
    /// typed values, says so, and bases the next save on the version now stored. Something new has no version: it is
    /// saved again as new, with the same identifier.
    /// </summary>
    private async Task<SirenEntity?> SaveAsync(CatalogEditorViewModel editor, SirenAction action, JsonElement body, bool isEdit,
        Func<Task<long>>? latestVersion, Action<long> baseOn)
    {
        try
        {
            return await SubmitAsync(action, body);
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            editor.ErrorMessage = Report(failure);
            if (failure is ManagementApiException { ErrorCode: ConcurrentChangeCode } && isEdit && latestVersion is not null)
            {
                try
                {
                    baseOn(await latestVersion());
                }
                catch (Exception reloadFailure) when (IsExpectedFailure(reloadFailure))
                {
                    editor.ErrorMessage = Report(reloadFailure);
                }
            }

            return null;
        }
    }

    private async Task<bool> SaveNodeAsync(CatalogEditorViewModel editor, SirenAction action, JsonElement body, bool isEdit,
        Func<Task<long>>? latestVersion, Action<long> baseOn) =>
        await SaveAsync(editor, action, body, isEdit, latestVersion, baseOn) is not null;

    private async Task<long> LatestFolderVersionAsync(Guid folderId)
    {
        var datapad = await GetAsync((_datapad ?? throw MissingAction()).FindLinkHref("self") ?? throw MissingAction());
        return SirenProperties.Read<DatapadProperties>(datapad.Properties).Folders.FirstOrDefault(folder => folder.FolderId == folderId)
                   ?.Version
               ?? throw MissingAction();
    }

    /// <summary>After a change, loads the datapad again, keeping the open folders, and selects <paramref name="nodeId"/>.</summary>
    private async Task ReloadAfterChangeAsync(bool isChanged, Guid? nodeId = null)
    {
        if (!isChanged)
        {
            return;
        }

        _nodeToSelect = nodeId;
        await LoadDatapadsCoreAsync(_collection?.FindLinkHref("self"));
        StatusMessage = Translate("actions.completed");
    }

    private void SelectSaved(SirenEntity saved)
    {
        var id = SirenProperties.Read<DatapadProperties>(saved.Properties).DatapadId;
        if (Datapads.FirstOrDefault(datapad => datapad.DatapadId == id) is { } shown)
        {
            SelectedDatapad = shown;
            KeepOnlySelectedDatapadForPrinting();
        }
    }

    /// <summary>
    /// The places a folder or file can go: the top of the datapad, then every folder by its path. Editing a folder leaves
    /// out the folder itself and every folder inside it, because a folder cannot go inside itself.
    /// </summary>
    private DatapadFolderChoice[] FolderChoices(Guid? movingFolderId, IReadOnlyList<DatapadFolderProperties>? current = null)
    {
        var folders = (current ?? _details?.Folders ?? []).ToDictionary(folder => folder.FolderId);
        return
        [
            new DatapadFolderChoice(null, Translate("datapads.topLevel")),
            .. folders.Values
                .Select(folder => (folder.FolderId, Path: FolderPath(folder.FolderId, folders, movingFolderId)))
                .Where(choice => choice.Path is not null)
                .OrderBy(choice => choice.Path, StringComparer.CurrentCultureIgnoreCase)
                .Select(choice => new DatapadFolderChoice(choice.FolderId, choice.Path!))
        ];
    }

    /// <summary>
    /// The folder's names from the top, joined by “/”; <see langword="null"/> when <paramref name="excludedId"/> is the
    /// folder or one of the folders above it. Walks up with a loop that stops after every folder was seen once.
    /// </summary>
    private static string? FolderPath(Guid folderId, Dictionary<Guid, DatapadFolderProperties> folders, Guid? excludedId)
    {
        var names = new List<string>();
        Guid? current = folderId;
        var steps = 0;
        while (current is { } id && folders.TryGetValue(id, out var folder) && steps++ <= folders.Count)
        {
            if (id == excludedId)
            {
                return null;
            }

            names.Add(folder.Name);
            current = folder.ParentFolderId;
        }

        names.Reverse();
        return string.Join(" / ", names);
    }

    /// <summary>
    /// The selected folder, or the folder the selected file is in; the top when nothing is selected or that folder is
    /// deleted.
    /// </summary>
    private Guid? TargetFolderId()
    {
        var folderId = SelectedNode is { IsFolder: true } folder ? folder.Id : SelectedNode?.Entry.ParentId;
        return folderId is { } id && Folder(id) is not null ? id : null;
    }

    private DatapadFolderProperties? Folder(Guid folderId) =>
        _details?.Folders.FirstOrDefault(folder => folder.FolderId == folderId);

    private SirenAction FolderAction(Guid folderId, string name) =>
        (_datapad?.Entities ?? [])
        .FirstOrDefault(entity => entity.Rel?.Contains(SirenRelations.DatapadFolder) == true
                                  && SirenProperties.Read<DatapadFolderProperties>(entity.Properties).FolderId == folderId)
        ?.FindAction(name) ?? throw MissingAction();

    private (int Own, int Inherited, bool IsGate)? Levels(Guid id) =>
        Folder(id) is { } folder
            ? (folder.EncryptionLevel, folder.InheritedLevel, folder.IsGate)
            : _details?.Files.FirstOrDefault(file => file.FileId == id) is { } file
                ? (file.EncryptionLevel, file.InheritedLevel, file.IsGate)
                : null;

    private DatapadLimits Limits()
    {
        var page = SirenProperties.Read<DatapadCollectionProperties>((_collection ?? throw MissingAction()).Properties);
        return new DatapadLimits(page.MaximumNameLength, page.MaximumTextLength, page.MinimumAccessCodeLength,
            page.MaximumAccessCodeLength, page.MaximumFolderNameLength, page.MaximumBodyLength, page.MaximumMediaPerFile);
    }

    private async Task OpenMediaLibraryAsync()
    {
        await _media.BrowseAsync(MediaHref, Locale);
        RefreshNode();
    }

    private string MediaHref => _collection?.FindLinkHref(SirenRelations.Media) ?? throw MissingAction();

    private async Task PreviewAsync()
    {
        if (CopiesPerDatapad() is not { } copies)
        {
            return;
        }

        var pdf = await DownloadAsync("preview-datapad-cards", new { datapadIds = SelectedDatapadIds(), copiesPerDatapad = copies });
        if (!await _dialogs.OpenPdfAsync(pdf, CardsFileName))
        {
            StatusMessage = Translate("players.cardsPreviewFailed");
        }
    }

    /// <summary>
    /// Makes the copies and opens their cards. A print that got no answer keeps its identifier, so printing the same
    /// datapads and count again resends it and the server returns the copies it already made instead of making more.
    /// </summary>
    private async Task PrintAsync()
    {
        if (CopiesPerDatapad() is not { } copies)
        {
            return;
        }

        var datapadIds = SelectedDatapadIds();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            TranslatePlural("datapads.confirmPrint", datapadIds.Length * copies),
            Translate("datapads.printCards"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        var printId = _unansweredPrint is { } unanswered && unanswered.Copies == copies
                                                         && unanswered.DatapadIds.SequenceEqual(datapadIds)
            ? unanswered.PrintId
            : Guid.NewGuid();
        _unansweredPrint = (printId, datapadIds, copies);
        var pdf = await DownloadAsync("print-datapad-cards", new { printId, datapadIds, copiesPerDatapad = copies });
        _unansweredPrint = null;
        _printToSelect = printId;
        var result = await _dialogs.OpenPdfAsync(pdf, CardsFileName)
            ? Translate("datapads.printed")
            : Translate("datapads.printedNotOpened");
        await ReportAndReloadAsync(result, LoadDetailsCoreAsync, "common.detailsNotReloaded");
    }

    private Task ReprintAsync() =>
        OpenReprintAsync("reprint-datapad-cards", new { copyIds = Copies.Where(SelectedCopies.Contains).Select(copy => copy.CopyId).ToArray() });

    /// <summary>Reprints every copy of the selected print, including the copies of the other datapads it covered.</summary>
    private Task ReprintSelectedPrintAsync() =>
        OpenReprintAsync("reprint-datapad-print", new { printId = (SelectedPrint ?? throw MissingAction()).PrintId });

    private async Task OpenReprintAsync(string actionName, object body)
    {
        var pdf = await DownloadAsync(actionName, body);
        if (!await _dialogs.OpenPdfAsync(pdf, CardsFileName))
        {
            StatusMessage = Translate("players.cardsPreviewFailed");
        }
    }

    private Task<byte[]> DownloadAsync(string actionName, object body) =>
        ApiClient.DownloadActionAsync(
            ApiBaseUrl,
            (_collection ?? throw MissingAction()).FindAction(actionName) ?? throw MissingAction(),
            JsonSerializer.SerializeToElement(body, JsonOptions),
            PdfMediaType,
            Locale);

    private Guid[] SelectedDatapadIds() =>
        [.. Datapads.Where(SelectedDatapads.Contains).Select(datapad => datapad.DatapadId)];

    /// <summary>The typed number of copies, or <see langword="null"/> after showing why it is not valid.</summary>
    private int? CopiesPerDatapad()
    {
        var limit = SirenProperties.Read<DatapadCollectionProperties>((_collection ?? throw MissingAction()).Properties)
            .MaximumCopiesPerDatapad;
        if (int.TryParse(CopiesPerDatapadText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var copies)
            && copies >= 1 && copies <= limit)
        {
            return copies;
        }

        StatusMessage = Localizer.TranslateApiError("errors.invalidDatapadCopyCount", Locale);
        return null;
    }

    private async Task ToggleCopyActiveAsync()
    {
        var copy = SelectedCopy ?? throw MissingAction();
        var copies = await GetAsync((_datapad ?? throw MissingAction()).FindLinkHref(SirenRelations.DatapadCopies)
                                    ?? throw MissingAction());
        var entity = (copies.Entities ?? []).FirstOrDefault(candidate =>
                         SirenProperties.Read<DatapadCopyProperties>(candidate.Properties).CopyId == copy.CopyId)
                     ?? throw MissingAction();
        var action = entity.FindAction(copy.IsActive ? "deactivate-datapad-copy" : "reactivate-datapad-copy")
                     ?? throw MissingAction();
        if (await ConfirmAsync(copy.IsActive ? "datapads.confirmDeactivateCopy" : "datapads.confirmReactivateCopy",
                copy.IsActive ? "datapads.deactivateCopy" : "datapads.reactivateCopy", copy.QrCode))
        {
            await SubmitAsync(action, null);
            await LoadDetailsCoreAsync();
            StatusMessage = Translate("actions.completed");
        }
    }

    private Task<bool> ConfirmAsync(string messageKey, string confirmKey, string name) =>
        _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate(messageKey), name),
            Translate(confirmKey),
            Translate("common.cancel")));

    private DatapadListItem ToListItem(SirenSubEntity entity)
    {
        var datapad = SirenProperties.Read<DatapadSummaryProperties>(entity.Properties);
        var name = datapad.IsArchived ? $"{datapad.Name} {Translate("datapads.archivedTag")}" : datapad.Name;
        return new DatapadListItem(datapad.DatapadId, datapad.Name, datapad.IsArchived, entity.Href ?? throw MissingAction(),
            $"{name} — {datapad.AccessCode}");
    }

    /// <summary>The name and level, with a tag when the item needs its own hack.</summary>
    private string TreeName(string name, int level, bool isGate)
    {
        var text = string.Format(CultureInfo.CurrentCulture, Translate("datapads.treeEntry"), name, level);
        return isGate ? $"{text} {Translate("datapads.gateTag")}" : text;
    }

    private string DeletedText(DeletedDatapadItemProperties item)
    {
        var time = item.DeletedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        return item.DeletedBy is { } deletedBy
            ? string.Format(CultureInfo.CurrentCulture, Translate("datapads.deletedBy"), deletedBy, time)
            : string.Format(CultureInfo.CurrentCulture, Translate("datapads.deletedByUnknown"), time);
    }

    private ItemCopyListItem ToCopyItem(DatapadCopyProperties copy) =>
        new(copy.CopyId, copy.PrintId, copy.QrCode, copy.IsActive,
            $"{copy.QrCode} {Translate(copy.IsActive ? "datapads.activeTag" : "datapads.deactivatedTag")}");

    private ItemPrintListItem ToPrintItem(IGrouping<Guid, DatapadCopyProperties> print)
    {
        var first = print.First();
        return new ItemPrintListItem(print.Key, string.Format(CultureInfo.CurrentCulture, Translate("datapads.printSummary"),
            first.PrintedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            first.PrintedBy ?? Translate("datapads.unknownAdministrator"),
            print.Count(),
            print.Count(copy => copy.IsActive)));
    }

    // Clearing the list resets the ListBox selection, so after a reload only the restored row stays selected.
    private void KeepOnlySelectedDatapadForPrinting()
    {
        foreach (var other in SelectedDatapads.Where(datapad => datapad != SelectedDatapad).ToArray())
        {
            SelectedDatapads.Remove(other);
        }

        if (SelectedDatapad is { } selected && !SelectedDatapads.Contains(selected))
        {
            SelectedDatapads.Add(selected);
        }
    }

    private bool CanPrint(string actionName) =>
        !IsBusy && SelectedDatapads.Count > 0 && _collection?.FindAction(actionName) is not null;

    // The datapad's changes act on one datapad, so they are off while several are selected.
    private bool CanUseDatapadAction(string actionName) =>
        CanWrite && !IsBusy && SelectedDatapad is not null && SelectedDatapads.Count <= 1 && _datapad?.FindAction(actionName) is not null;

    private bool CanChangeNode(string folderAction, string fileAction) =>
        CanWrite && !IsBusy && SelectedDatapads.Count <= 1 && SelectedNode is { } node
        && (node.IsFolder
            ? (_datapad?.Entities ?? []).Any(entity => entity.Rel?.Contains(SirenRelations.DatapadFolder) == true
                                                        && SirenProperties.Read<DatapadFolderProperties>(entity.Properties).FolderId == node.Id
                                                        && entity.FindAction(folderAction) is not null)
            : _file?.FindAction(fileAction) is not null);
}
