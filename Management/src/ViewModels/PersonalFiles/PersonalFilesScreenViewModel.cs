using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.Storages;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

/// <summary>
/// The Personal files screen (SPEC-39): find a character by number, name or Storage label, choose one of its Storages,
/// and read its folders and files as a tree. The only change it offers is the level of the Storage itself (SPEC-69);
/// reading a Storage nobody has used stores nothing.
/// </summary>
public sealed class PersonalFilesScreenViewModel : ScreenViewModel
{
    private const string StaleVersionCode = "errors.staleVersion";
    private readonly string _charactersHref;
    private readonly ContentTreeState _tree = new();
    private readonly MediaCache _media;
    private readonly AsyncCommand _loadCharacterCommand;
    private readonly AsyncCommand _loadTreeCommand;
    private readonly AsyncCommand _loadFileCommand;
    private readonly AsyncCommand _repeatSearchCommand;
    private SirenEntity? _characters;
    private CharacterProperties[] _found = [];
    private Dictionary<Guid, string> _foundHrefs = [];
    private bool _hasSearched;
    private bool _hasMoreMatches;
    private string? _lastSearch;
    private bool _showArchivedCharacters;
    private string _searchText = string.Empty;
    private PersonalFilesCharacterChoice? _selectedCharacter;
    private string? _storagesHref;
    private (CharacterStorageProperties Storage, string Href)[] _storages = [];
    private bool _hasLoadedStorages;
    private CharacterStorageTreeProperties? _storage;
    private SirenAction? _setLevelAction;
    private decimal? _storageLevel;
    private Dictionary<Guid, string> _fileHrefs = [];
    private ContentTreeEntry[] _entries = [];
    private CharacterStorageFileDetailsProperties? _file;
    private PersonalFilesStorageChoice? _selectedStorage;
    private ContentTreeSortChoice? _selectedSort;
    private ContentTreeNode? _selectedNode;
    private bool _isRefreshingLists;
    private int _searchGeneration;
    private int _characterGeneration;
    private int _treeGeneration;
    private int _fileGeneration;

    public PersonalFilesScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        string apiBaseUrl,
        string locale,
        string charactersHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _charactersHref = charactersHref;
        _media = new MediaCache(apiClient, apiBaseUrl);
        _loadCharacterCommand = new AsyncCommand(() => RunAsync(LoadCharacterCoreAsync), HandleUnexpectedFailure);
        _loadTreeCommand = new AsyncCommand(() => RunAsync(LoadTreeCoreAsync), HandleUnexpectedFailure);
        _loadFileCommand = new AsyncCommand(() => RunAsync(LoadFileCoreAsync), HandleUnexpectedFailure);
        FindCharactersCommand = new AsyncCommand(() => RunAsync(() => FindCharactersAsync(SearchText.Trim())),
            HandleUnexpectedFailure, () => !IsBusy && !string.IsNullOrWhiteSpace(SearchText));
        _repeatSearchCommand = new AsyncCommand(() => RunAsync(RepeatSearchAsync), HandleUnexpectedFailure);
        ReloadCommand = new AsyncCommand(() => RunAsync(ReloadCoreAsync), HandleUnexpectedFailure,
            () => !IsBusy && HasCharacter);
        SetLevelCommand = new AsyncCommand(() => RunAsync(SetLevelCoreAsync), HandleUnexpectedFailure,
            () => !IsBusy && CanSetLevel);
        ReplaceAll(SortChoices, NewSortChoices());
        _selectedSort = SortChoices[0];
    }

    public AsyncCommand FindCharactersCommand { get; }

    public AsyncCommand ReloadCommand { get; }

    public AsyncCommand SetLevelCommand { get; }

    public ObservableCollection<PersonalFilesCharacterChoice> FoundCharacters { get; } = [];

    public ObservableCollection<PersonalFilesStorageChoice> Storages { get; } = [];

    public ObservableCollection<ContentTreeSortChoice> SortChoices { get; } = [];

    public ObservableCollection<ContentTreeNode> TreeRoots { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            OnPropertyChanged();
            FindCharactersCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Whether the search also finds archived characters, whose files stay readable.</summary>
    public bool ShowArchivedCharacters
    {
        get => _showArchivedCharacters;
        set
        {
            if (_showArchivedCharacters == value)
            {
                return;
            }

            _showArchivedCharacters = value;
            OnPropertyChanged();
            _repeatSearchCommand.Execute(null);
        }
    }

    public PersonalFilesCharacterChoice? SelectedCharacter
    {
        get => _selectedCharacter;
        set
        {
            if (_selectedCharacter == value || _isRefreshingLists)
            {
                return;
            }

            _selectedCharacter = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CharacterPlaceholder));
            OnPropertyChanged(nameof(HasCharacterPlaceholder));
            OnPropertyChanged(nameof(HasCharacter));
            ForgetCharacter();
            _loadCharacterCommand.Execute(null);
        }
    }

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

    /// <summary>The level typed for the Storage itself; it starts as the saved one.</summary>
    public decimal? StorageLevel
    {
        get => _storageLevel;
        set
        {
            if (_storageLevel == value)
            {
                return;
            }

            _storageLevel = value;
            OnPropertyChanged();
        }
    }

    public string Title => Translate("personalFiles.title");

    public string HelpText => Translate("personalFiles.help");

    public string SearchLabel => Translate("personalFiles.search");

    public string FindLabel => Translate("players.search");

    public string ShowArchivedCharactersLabel => Translate("characters.showArchived");

    public string CharacterLabel => Translate("personalFiles.character");

    public string StorageLabel => Translate("personalFiles.storage");

    public string SortLabel => Translate("personalFiles.sort");

    public string TreeHeading => Translate("personalFiles.tree");

    public string NodeHeading => Translate("personalFiles.selectedItem");

    public string ReloadLabel => Translate("common.reload");

    public string StorageLevelLabel => Translate("networks.protectionLevel");

    public string StorageLevelHelp => Translate("personalFiles.levelHelp");

    public string SetLevelLabel => Translate("personalFiles.setLevel");

    public bool HasFoundCharacters => FoundCharacters.Count > 0;

    /// <summary>Says when nothing matches, or when the search found more than one page and only the first is listed.</summary>
    public string? SearchMessage => !_hasSearched ? null
        : !HasFoundCharacters ? Translate("common.noResults")
        : _hasMoreMatches ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.moreMatches"), FoundCharacters.Count)
        : null;

    public bool HasSearchMessage => SearchMessage is not null;

    public string? CharacterPlaceholder => SelectedCharacter is null ? Translate("personalFiles.chooseCharacter") : null;

    public bool HasCharacterPlaceholder => CharacterPlaceholder is not null;

    public bool HasCharacter => SelectedCharacter is not null;

    public bool HasStorages => Storages.Count > 0;

    /// <summary>A single Storage is chosen at once; its choice stays in sight, with its label, but cannot change.</summary>
    public bool CanChooseStorage => Storages.Count > 1;

    public string? StoragesPlaceholder => _hasLoadedStorages && !HasStorages ? Translate("personalFiles.noStorages") : null;

    public bool HasStoragesPlaceholder => StoragesPlaceholder is not null;

    public string? StoragePlaceholder => HasStorages && SelectedStorage is null ? Translate("personalFiles.chooseStorage") : null;

    public bool HasStoragePlaceholder => StoragePlaceholder is not null;

    public bool HasStorage => _storage is not null;

    /// <summary>Whether the level can be changed; everybody else only reads it.</summary>
    public bool CanSetLevel => _setLevelAction is not null;

    public bool IsLevelReadOnly => HasStorage && !CanSetLevel;

    public string StorageLevelText => _storage is { } storage
        ? string.Format(CultureInfo.CurrentCulture, Translate("networks.protectionLevelValue"), storage.ProtectionLevel)
        : string.Empty;

    public bool HasTree => TreeRoots.Count > 0;

    public string? TreePlaceholder => HasStorage && !HasTree ? Translate("personalFiles.emptyTree") : null;

    public bool HasTreePlaceholder => TreePlaceholder is not null;

    public bool HasNode => SelectedNode is not null;

    public string? NodePlaceholder => HasTree && !HasNode ? Translate("personalFiles.selectItem") : null;

    public bool HasNodePlaceholder => NodePlaceholder is not null;

    public string NodeName => SelectedNode?.Entry.Name ?? string.Empty;

    public string NodeCreatedText => Item(SelectedNode) is { } item
        ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.createdAt"), FormatTime(item.CreatedAtUtc))
        : string.Empty;

    public string NodeChangedText => Item(SelectedNode) is { } item
        ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.changedAt"), FormatTime(item.ChangedAtUtc))
        : string.Empty;

    public string NodeLevelText => Item(SelectedNode) is { } item
        ? string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.levelText"), item.Own, item.Inherited)
        : string.Empty;

    /// <summary>Whether the selected item needs its own hack: its level is higher than the level above it.</summary>
    public bool IsNodeGate => Item(SelectedNode) is { IsGate: true };

    public string NodeGateText => Translate("personalFiles.gateText");

    public string EncryptionHistoryHeading => Translate("personalFiles.encryptionHistory");

    /// <summary>Every encryption of the selected item, newest first: its level, who helped, and when.</summary>
    public IReadOnlyList<string> NodeEncryptions =>
        [.. (Item(SelectedNode)?.Encryptions ?? []).Select(EncryptionText)];

    public bool HasNodeEncryptions => NodeEncryptions.Count > 0;

    /// <summary>The selected file's body as the character sees it, with the pictures downloaded so far.</summary>
    public IReadOnlyList<ContentBlock> NodePreview { get; private set; } = [];

    public bool HasNodePreview => SelectedNode is { IsFolder: false } node && _file?.File.FileId == node.Id;

    public override async Task LoadAsync()
    {
        await RunAsync(async () => _characters = await GetAsync(_charactersHref));
        IsLoaded = true;
    }

    private protected override void OnLocaleChanged()
    {
        var sort = SelectedSort?.Sort ?? ContentTreeSort.Name;
        ReplaceAll(SortChoices, NewSortChoices());
        _selectedSort = SortChoices.First(choice => choice.Sort == sort);
        OnPropertyChanged(nameof(SelectedSort));
        ShowFoundCharacters();
        ShowStorages();
        ShowStorage(_storage);
        RefreshNode();
        foreach (var name in new[]
                 {
                     nameof(Title), nameof(HelpText), nameof(SearchLabel), nameof(FindLabel), nameof(ShowArchivedCharactersLabel),
                     nameof(CharacterLabel),
                     nameof(StorageLabel), nameof(SortLabel), nameof(TreeHeading), nameof(NodeHeading), nameof(ReloadLabel),
                     nameof(StorageLevelLabel), nameof(StorageLevelHelp), nameof(SetLevelLabel),
                     nameof(NodeGateText), nameof(EncryptionHistoryHeading), nameof(SearchMessage), nameof(CharacterPlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private protected override void NotifyCommandsChanged()
    {
        FindCharactersCommand.NotifyCanExecuteChanged();
        ReloadCommand.NotifyCanExecuteChanged();
        SetLevelCommand.NotifyCanExecuteChanged();
    }

    private ContentTreeSortChoice[] NewSortChoices() =>
    [
        new(ContentTreeSort.Name, Translate("personalFiles.sortByName")),
        new(ContentTreeSort.CreatedAt, Translate("personalFiles.sortByCreation"))
    ];

    private Task RepeatSearchAsync() => _lastSearch is { } search ? FindCharactersAsync(search) : Task.CompletedTask;

    private async Task FindCharactersAsync(string text)
    {
        _lastSearch = text;
        var generation = ++_searchGeneration;
        var characters = _characters ??= await GetAsync(_charactersHref);
        var search = characters.FindAction("search-characters") ?? throw MissingAction();
        var results = await GetAsync(search.ToQueryHref(new Dictionary<string, string?>
        {
            ["search"] = text,
            ["includeArchived"] = ShowArchivedCharacters ? "true" : null
        }));
        if (generation != _searchGeneration)
        {
            return;
        }

        var entities = (results.Entities ?? []).Where(entity => entity.Href is not null).ToArray();
        _found = [.. entities.Select(entity => SirenProperties.Read<CharacterProperties>(entity.Properties))];
        _foundHrefs = _found.Zip(entities).ToDictionary(pair => pair.First.CharacterId, pair => pair.Second.Href!);
        _hasMoreMatches = results.FindLinkHref(SirenRelations.Next) is not null;
        _hasSearched = true;
        ShowFoundCharacters();
        if (FoundCharacters is [var only])
        {
            SelectedCharacter = only;
        }
    }

    /// <summary>Lists the found characters, keeping the chosen one only while it is still found.</summary>
    private void ShowFoundCharacters()
    {
        var chosenId = SelectedCharacter?.CharacterId;
        _isRefreshingLists = true;
        try
        {
            ReplaceAll(FoundCharacters, _found.Select(character =>
                new PersonalFilesCharacterChoice(character.CharacterId, _foundHrefs[character.CharacterId],
                    CharacterName(character))));
        }
        finally
        {
            _isRefreshingLists = false;
        }

        var kept = FoundCharacters.FirstOrDefault(character => character.CharacterId == chosenId);
        if (kept is null && _selectedCharacter is not null)
        {
            ++_characterGeneration;
            ForgetCharacter();
        }

        _selectedCharacter = kept;
        OnPropertyChanged(nameof(SelectedCharacter));
        foreach (var name in new[]
                 {
                     nameof(HasFoundCharacters), nameof(SearchMessage), nameof(HasSearchMessage), nameof(CharacterPlaceholder),
                     nameof(HasCharacterPlaceholder), nameof(HasCharacter)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private string CharacterName(CharacterProperties character)
    {
        var name = $"#{character.Number} {character.Name} — {character.PlayerDisplayName}";
        return character.IsArchived ? $"{name} {Translate("characters.archivedTag")}" : name;
    }

    /// <summary>Drops what was shown of the previous character, so none of it is mistaken for the new one's.</summary>
    private void ForgetCharacter()
    {
        ++_treeGeneration;
        ++_fileGeneration;
        _storagesHref = null;
        _storages = [];
        _hasLoadedStorages = false;
        _selectedStorage = null;
        _tree.Reset();
        ShowStorages();
        ShowStorage(null);
        ReloadCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Starts again from the step that failed: the character itself when its Storages link was never read.</summary>
    private Task ReloadCoreAsync() => _storagesHref is null ? LoadCharacterCoreAsync() : LoadStoragesCoreAsync();

    private async Task LoadCharacterCoreAsync()
    {
        var generation = ++_characterGeneration;
        if (SelectedCharacter is not { } chosen)
        {
            return;
        }

        var character = await GetAsync(chosen.Href);
        if (generation != _characterGeneration)
        {
            return;
        }

        _storagesHref = character.FindLinkHref(SirenRelations.CharacterStorages) ?? throw MissingAction();
        ReloadCommand.NotifyCanExecuteChanged();
        await LoadStoragesCoreAsync();
    }

    /// <summary>Loads the Storages and the chosen one's tree, keeping the chosen Storage, folders and item when they remain.</summary>
    private async Task LoadStoragesCoreAsync()
    {
        if (_storagesHref is not { } href)
        {
            return;
        }

        var generation = _characterGeneration;
        var collection = await GetAsync(href);
        if (generation != _characterGeneration)
        {
            return;
        }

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
                     nameof(HasStorages), nameof(CanChooseStorage), nameof(StoragesPlaceholder), nameof(HasStoragesPlaceholder),
                     nameof(StoragePlaceholder), nameof(HasStoragePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private PersonalFilesStorageChoice ToChoice(CharacterStorageProperties storage, string href)
    {
        var network = storage.IsOpen ? storage.NetworkName : $"{storage.NetworkName} {Translate("personalFiles.closedTag")}";
        var label = storage.StorageId is { } id ? $"#{id:D}@{storage.NetworkCode}" : Translate("personalFiles.notUsedYet");
        return new PersonalFilesStorageChoice(storage.NetworkId, href, storage.IsOpen, $"{network} · {label}");
    }

    private async Task LoadTreeCoreAsync()
    {
        var generation = ++_treeGeneration;
        var storage = SelectedStorage is { } chosen ? await GetAsync(chosen.Href) : null;
        if (generation != _treeGeneration)
        {
            return;
        }

        _storage = storage is null ? null : SirenProperties.Read<CharacterStorageTreeProperties>(storage.Properties);
        _setLevelAction = storage?.FindAction("set-storage-level");
        StorageLevel = _storage?.ProtectionLevel;
        _fileHrefs = (storage?.Entities ?? [])
            .Where(entity => entity.Href is not null && entity.Rel?.Contains(SirenRelations.CharacterStorageFile) == true)
            .ToDictionary(entity => SirenProperties.Read<CharacterStorageFileProperties>(entity.Properties).FileId,
                entity => entity.Href!);
        ShowStorage(_storage);
        await LoadFileCoreAsync();
    }

    private async Task SetLevelCoreAsync()
    {
        if (_setLevelAction is not { } action || _storage is not { } storage)
        {
            return;
        }

        if (!ProtectionLevels.IsValid(StorageLevel))
        {
            StatusMessage = Localizer.TranslateApiError("errors.invalidProtectionLevel", Locale);
            return;
        }

        string result;
        try
        {
            await SubmitAsync(action, JsonSerializer.SerializeToElement(new
            {
                levelVersion = storage.LevelVersion,
                protectionLevel = (int)StorageLevel!.Value
            }));
            result = Translate("personalFiles.levelSaved");
        }
        catch (ManagementApiException failure) when (failure.ErrorCode == StaleVersionCode)
        {
            result = Describe(failure);
        }

        // The first level gives an unused Storage its identifier, which its choice in the list shows.
        await ReportAndReloadAsync(result, LoadStoragesCoreAsync, "workbenchProducts.notReloaded");
    }

    private void ShowStorage(CharacterStorageTreeProperties? storage)
    {
        _storage = storage;
        if (storage is null)
        {
            _setLevelAction = null;
        }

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
                     nameof(HasStorage), nameof(HasTree), nameof(TreePlaceholder), nameof(HasTreePlaceholder),
                     nameof(CanSetLevel), nameof(IsLevelReadOnly), nameof(StorageLevelText)
                 })
        {
            OnPropertyChanged(name);
        }

        SetLevelCommand.NotifyCanExecuteChanged();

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
                     nameof(HasNode), nameof(NodeName), nameof(NodeCreatedText), nameof(NodeChangedText), nameof(NodeLevelText),
                     nameof(IsNodeGate), nameof(NodeEncryptions), nameof(HasNodeEncryptions), nameof(NodePreview),
                     nameof(HasNodePreview), nameof(NodePlaceholder), nameof(HasNodePlaceholder)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private string EncryptionText(CharacterStorageEncryptionProperties encryption) =>
        string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.encryptionEntry"), encryption.Level,
            encryption is { HelperNumber: { } number, HelperName: { } name }
                ? $"#{number} {name}"
                : Translate("personalFiles.unknownHelper"),
            FormatTime(encryption.EncryptedAtUtc));

    private (int Own, int Inherited, bool IsGate, DateTimeOffset CreatedAtUtc, DateTimeOffset ChangedAtUtc,
        IReadOnlyList<CharacterStorageEncryptionProperties>? Encryptions)? Item(ContentTreeNode? node) =>
        node is null ? null
        : _storage?.Folders.FirstOrDefault(folder => folder.FolderId == node.Id) is { } folder
            ? (folder.EncryptionLevel, folder.InheritedLevel, folder.IsGate, folder.CreatedAtUtc, folder.ChangedAtUtc,
                folder.Encryptions)
            : _storage?.Files.FirstOrDefault(file => file.FileId == node.Id) is { } file
                ? (file.EncryptionLevel, file.InheritedLevel, file.IsGate, file.CreatedAtUtc, file.ChangedAtUtc,
                    file.Encryptions)
                : null;

    private static string FormatTime(DateTimeOffset value) => value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    /// <summary>The name, its level when it has one, and a tag when the item needs its own hack.</summary>
    private string TreeName(string name, int level, bool isGate)
    {
        var text = level == 0
            ? name
            : string.Format(CultureInfo.CurrentCulture, Translate("personalFiles.treeEntry"), name, level);
        return isGate ? $"{text} {Translate("personalFiles.gateTag")}" : text;
    }
}
