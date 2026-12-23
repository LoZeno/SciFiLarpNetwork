using System.Collections.ObjectModel;
using System.Globalization;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.Storages;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

/// <summary>
/// The personal files window (SPEC-39): one character's Storages, each shown as a read-only tree of folders and files.
/// It offers no change; reading a Storage nobody has used stores nothing.
/// </summary>
public sealed class PersonalFilesViewModel : ScreenViewModel
{
    private readonly string _storagesHref;
    private readonly string _characterName;
    private readonly ContentTreeState _tree = new();
    private readonly MediaCache _media;
    private readonly AsyncCommand _loadTreeCommand;
    private readonly AsyncCommand _loadFileCommand;
    private (CharacterStorageProperties Storage, string Href)[] _storages = [];
    private bool _hasLoadedStorages;
    private CharacterStorageTreeProperties? _storage;
    private Dictionary<Guid, string> _fileHrefs = [];
    private ContentTreeEntry[] _entries = [];
    private CharacterStorageFileDetailsProperties? _file;
    private PersonalFilesStorageChoice? _selectedStorage;
    private ContentTreeSortChoice? _selectedSort;
    private ContentTreeNode? _selectedNode;
    private bool _isRefreshingLists;
    private int _treeGeneration;
    private int _fileGeneration;

    public PersonalFilesViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        string apiBaseUrl,
        string locale,
        string storagesHref,
        string characterName)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _storagesHref = storagesHref;
        _characterName = characterName;
        _media = new MediaCache(apiClient, apiBaseUrl);
        _loadTreeCommand = new AsyncCommand(() => RunAsync(LoadTreeCoreAsync), HandleUnexpectedFailure);
        _loadFileCommand = new AsyncCommand(() => RunAsync(LoadFileCoreAsync), HandleUnexpectedFailure);
        ReloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure, () => !IsBusy);
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
        ReplaceAll(SortChoices, NewSortChoices());
        _selectedSort = SortChoices[0];
    }

    public event EventHandler? CloseRequested;

    public AsyncCommand ReloadCommand { get; }

    public DelegateCommand CloseCommand { get; }

    public ObservableCollection<PersonalFilesStorageChoice> Storages { get; } = [];

    public ObservableCollection<ContentTreeSortChoice> SortChoices { get; } = [];

    public ObservableCollection<ContentTreeNode> TreeRoots { get; } = [];

    public PersonalFilesStorageChoice? SelectedStorage
    {
        get => _selectedStorage;
        set
        {
            if (_selectedStorage == value || _isRefreshingLists)
            {
                return;
            }

            _selectedStorage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StoragePlaceholder));
            OnPropertyChanged(nameof(HasStoragePlaceholder));
            _tree.Reset();
            ShowStorage(null);
            _loadTreeCommand.Execute(null);
        }
    }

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

            _selectedNode = value;
            OnPropertyChanged();
            _file = null;
            RefreshNode();
            _loadFileCommand.Execute(null);
        }
    }

    public string Title => string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.title"), _characterName);

    public string HelpText => Translate("personalFiles.help");

    public string StorageLabel => Translate("personalFiles.storage");

    public string SortLabel => Translate("personalFiles.sort");

    public string TreeHeading => Translate("personalFiles.tree");

    public string NodeHeading => Translate("personalFiles.selectedItem");

    public string ReloadLabel => Translate("common.reload");

    public string CloseLabel => Translate("common.close");

    public bool HasStorages => Storages.Count > 0;

    public string? StoragesPlaceholder => _hasLoadedStorages && !HasStorages ? Translate("personalFiles.noStorages") : null;

    public bool HasStoragesPlaceholder => StoragesPlaceholder is not null;

    public string? StoragePlaceholder => HasStorages && SelectedStorage is null ? Translate("personalFiles.chooseStorage") : null;

    public bool HasStoragePlaceholder => StoragePlaceholder is not null;

    public bool HasStorage => _storage is not null;

    public bool HasTree => TreeRoots.Count > 0;

    public string? TreePlaceholder => HasStorage && !HasTree ? Translate("personalFiles.emptyTree") : null;

    public bool HasTreePlaceholder => TreePlaceholder is not null;

    public bool HasNode => SelectedNode is not null;

    public string? NodePlaceholder => HasTree && !HasNode ? Translate("personalFiles.selectItem") : null;

    public bool HasNodePlaceholder => NodePlaceholder is not null;

    public string NodeName => SelectedNode?.Entry.Name ?? string.Empty;

    public string NodeLevelText => SelectedNode is { } node && Levels(node.Id) is { } levels
        ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.levelText"), levels.Own, levels.Inherited)
        : string.Empty;

    /// <summary>Whether the selected item needs its own hack: its level is higher than the level above it.</summary>
    public bool IsNodeGate => SelectedNode is { } node && Levels(node.Id) is { IsGate: true };

    public string NodeGateText => Translate("personalFiles.gateText");

    /// <summary>The selected file's body as the character sees it, with the pictures downloaded so far.</summary>
    public IReadOnlyList<ContentBlock> NodePreview { get; private set; } = [];

    public bool HasNodePreview => SelectedNode is { IsFolder: false } node && _file?.File.FileId == node.Id;

    public override async Task LoadAsync()
    {
        await RunAsync(LoadStoragesCoreAsync);
        IsLoaded = true;
    }

    private protected override void OnLocaleChanged()
    {
        var sort = SelectedSort?.Sort ?? ContentTreeSort.Name;
        ReplaceAll(SortChoices, NewSortChoices());
        _selectedSort = SortChoices.First(choice => choice.Sort == sort);
        OnPropertyChanged(nameof(SelectedSort));
        ShowStorages();
        ShowStorage(_storage);
        RefreshNode();
        foreach (var name in new[]
                 {
                     nameof(Title), nameof(HelpText), nameof(StorageLabel), nameof(SortLabel), nameof(TreeHeading),
                     nameof(NodeHeading), nameof(ReloadLabel), nameof(CloseLabel), nameof(NodeGateText)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private protected override void NotifyCommandsChanged() => ReloadCommand.NotifyCanExecuteChanged();

    private ContentTreeSortChoice[] NewSortChoices() =>
    [
        new(ContentTreeSort.Name, Translate("personalFiles.sortByName")),
        new(ContentTreeSort.CreatedAt, Translate("personalFiles.sortByCreation"))
    ];

    /// <summary>Loads the Storages and the chosen one's tree, keeping the chosen Storage, folders and item when they remain.</summary>
    private async Task LoadStoragesCoreAsync()
    {
        var collection = await GetAsync(_storagesHref);
        _storages =
        [
            .. (collection.Entities ?? [])
                .Where(entity => entity.Rel?.Contains(SirenRelations.CharacterStorage) == true && entity.Href is not null)
                .Select(entity => (SirenProperties.Read<CharacterStorageProperties>(entity.Properties), entity.Href!))
        ];
        _hasLoadedStorages = true;
        ShowStorages();
        await LoadTreeCoreAsync();
    }

    /// <summary>Lists the Storages; one alone is chosen at once.</summary>
    private void ShowStorages()
    {
        var chosenId = SelectedStorage?.NetworkId;
        _isRefreshingLists = true;
        try
        {
            ReplaceAll(Storages, _storages.Select(storage => ToChoice(storage.Storage, storage.Href)));
        }
        finally
        {
            _isRefreshingLists = false;
        }

        _selectedStorage = Storages.FirstOrDefault(storage => storage.NetworkId == chosenId)
                           ?? (Storages.Count == 1 ? Storages[0] : null);
        OnPropertyChanged(nameof(SelectedStorage));
        foreach (var name in new[]
                 {
                     nameof(HasStorages), nameof(StoragesPlaceholder), nameof(HasStoragesPlaceholder), nameof(StoragePlaceholder),
                     nameof(HasStoragePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private PersonalFilesStorageChoice ToChoice(CharacterStorageProperties storage, string href) =>
        new(storage.NetworkId, href, storage.IsOpen,
            storage.IsOpen ? storage.NetworkName : $"{storage.NetworkName} {Translate("personalFiles.closedTag")}");

    private async Task LoadTreeCoreAsync()
    {
        var generation = ++_treeGeneration;
        var storage = SelectedStorage is { } chosen ? await GetAsync(chosen.Href) : null;
        if (generation != _treeGeneration)
        {
            return;
        }

        _storage = storage is null ? null : SirenProperties.Read<CharacterStorageTreeProperties>(storage.Properties);
        _fileHrefs = (storage?.Entities ?? [])
            .Where(entity => entity.Href is not null && entity.Rel?.Contains(SirenRelations.CharacterStorageFile) == true)
            .ToDictionary(entity => SirenProperties.Read<CharacterStorageFileProperties>(entity.Properties).FileId,
                entity => entity.Href!);
        ShowStorage(_storage);
        await LoadFileCoreAsync();
    }

    private void ShowStorage(CharacterStorageTreeProperties? storage)
    {
        _storage = storage;
        _entries = storage is null
            ? []
            :
            [
                .. storage.Folders.Select(folder => new ContentTreeEntry(folder.FolderId, true, folder.ParentFolderId, folder.Name,
                    folder.CreatedAtUtc, TreeName(folder.Name, folder.EncryptionLevel, folder.IsGate))),
                .. storage.Files.Select(file => new ContentTreeEntry(file.FileId, false, file.ParentFolderId, file.Title,
                    file.CreatedAtUtc, TreeName(file.Title, file.EncryptionLevel, file.IsGate)))
            ];
        RebuildTree(SelectedNode?.Id);
    }

    /// <summary>Builds the tree again, selecting <paramref name="selectedId"/> when it still exists.</summary>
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

        var selected = selectedId is { } id ? FindNode(id) : null;
        if (selected?.Id != _file?.File.FileId)
        {
            _file = null;
        }

        _selectedNode = selected;
        OnPropertyChanged(nameof(SelectedNode));
        foreach (var name in new[]
                 {
                     nameof(HasStorage), nameof(HasTree), nameof(TreePlaceholder), nameof(HasTreePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }

        RefreshNode();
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
    private async Task LoadFileCoreAsync()
    {
        var generation = ++_fileGeneration;
        SirenEntity? file = null;
        if (SelectedNode is { IsFolder: false } node && _fileHrefs.TryGetValue(node.Id, out var href))
        {
            file = await GetAsync(href);
        }

        if (generation != _fileGeneration)
        {
            return;
        }

        _file = file is null ? null : SirenProperties.Read<CharacterStorageFileDetailsProperties>(file.Properties);
        if (file is not null)
        {
            _media.Remember((file.Entities ?? []).Select(MediaMappings.ToMediaItem));
        }

        RefreshNode();
        if (_file is { } details && await _media.LoadPicturesAsync(details.Media.Select(media => media.MediaId), Locale))
        {
            RefreshNode();
        }
    }

    private void RefreshNode()
    {
        NodePreview = HasNodePreview && _file is { } details
            ? new ContentPreviewBuilder(_media.Find, Translate).Build(details.Body)
            : [];
        foreach (var name in new[]
                 {
                     nameof(HasNode), nameof(NodeName), nameof(NodeLevelText), nameof(IsNodeGate), nameof(NodePreview),
                     nameof(HasNodePreview), nameof(NodePlaceholder), nameof(HasNodePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private (int Own, int Inherited, bool IsGate)? Levels(Guid id) =>
        _storage?.Folders.FirstOrDefault(folder => folder.FolderId == id) is { } folder
            ? (folder.EncryptionLevel, folder.InheritedLevel, folder.IsGate)
            : _storage?.Files.FirstOrDefault(file => file.FileId == id) is { } file
                ? (file.EncryptionLevel, file.InheritedLevel, file.IsGate)
                : null;

    /// <summary>The name, its level when it has one, and a tag when the item needs its own hack.</summary>
    private string TreeName(string name, int level, bool isGate)
    {
        var text = level == 0
            ? name
            : string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.treeEntry"), name, level);
        return isGate ? $"{text} {Translate("personalFiles.gateTag")}" : text;
    }
}
