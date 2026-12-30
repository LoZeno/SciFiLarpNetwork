using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// The character dialog. Status and death date can be changed only for an existing character; a new character is
/// always Active. The networks and inboxes are edited in <see cref="Networks"/>.
/// </summary>
public sealed class CharacterEditorViewModel : CatalogEditorViewModel
{
    private const string NumberType = "number";
    private const string DeadStatus = "dead";
    private const string NpcKind = "npc";
    private readonly Func<CharacterEditorViewModel, Task<bool>> _submit;
    private CharacterStatRowViewModel[] _statRows = [];
    private string _characterTitle = string.Empty;
    private string _species = string.Empty;
    private string _gender = string.Empty;
    private string _characterType = string.Empty;
    private CategoryReferenceProperties? _shownSpecies;
    private CategoryReferenceProperties? _shownCharacterType;
    private string _experiencePoints = "0";
    private RosterChoice? _selectedStatus;
    private RosterChoice? _selectedKind;
    private DateTimeOffset? _deathDate;
    private string _qrIdentifier = string.Empty;
    private string? _signInUserName;
    private bool _showArchivedStats;
    private Func<Task>? _manageSkills;
    private string? _affectedNames;

    internal CharacterEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        IReadOnlyList<RosterChoice> statuses,
        IReadOnlyList<RosterChoice> kinds,
        IReadOnlyList<RosterChoice> statTypes,
        bool isExisting,
        Func<CharacterEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Statuses = statuses;
        Kinds = kinds;
        StatTypes = statTypes;
        Networks = new CharacterNetworksViewModel(() => Name);
        IsExisting = isExisting;
        _selectedStatus = statuses.Count > 0 ? statuses[0] : null;
        _submit = submit;
        AddNewStatCommand = new DelegateCommand(() => NewStats.Add(new NewCharacterStatRowViewModel(StatTypes, row => NewStats.Remove(row))));
        ManageSkillsCommand = new AsyncCommand(
            () => _manageSkills?.Invoke() ?? Task.CompletedTask,
            HandleManageSkillsFailure,
            () => _manageSkills is not null && !IsSaving);
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsSaving))
            {
                ManageSkillsCommand.NotifyCanExecuteChanged();
            }
            else if (e.PropertyName == nameof(Name))
            {
                Networks.CharacterNameChanged();
            }
        };
    }

    /// <summary>Opens the character's talents and skills window; available only for a saved character.</summary>
    public AsyncCommand ManageSkillsCommand { get; }

    public bool CanManageSkills => _manageSkills is not null;

    public string ManageSkillsLabel => Translate("characterSkills.manage");

    public IReadOnlyList<RosterChoice> Statuses { get; }

    public IReadOnlyList<RosterChoice> Kinds { get; }

    public IReadOnlyList<RosterChoice> StatTypes { get; }

    public CharacterNetworksViewModel Networks { get; }

    /// <summary>Whether the dialog edits a saved character; only then can the status change.</summary>
    public bool IsExisting { get; }

    public DelegateCommand AddNewStatCommand { get; }

    /// <summary>The stats shown: every stat when <see cref="ShowArchivedStats"/> is set, otherwise the unarchived ones.</summary>
    public ObservableCollection<CharacterStatRowViewModel> Stats { get; } = [];

    public ObservableCollection<NewCharacterStatRowViewModel> NewStats { get; } = [];

    /// <summary>Species that are not archived, suggested while typing; a new name creates the species on save.</summary>
    public ObservableCollection<string> SpeciesSuggestions { get; } = [];

    /// <summary>Character types that are not archived, suggested while typing; a new name creates the type on save.</summary>
    public ObservableCollection<string> CharacterTypeSuggestions { get; } = [];

    public string CharacterNameLabel => Translate("characters.name");

    public string CharacterTitleLabel => Translate("characters.title");

    public string SpeciesLabel => Translate("characters.species");

    public string GenderLabel => Translate("characters.gender");

    public string CharacterTypeLabel => Translate("characters.characterType");

    public string ExperiencePointsLabel => Translate("characters.experiencePoints");

    public string StatusLabel => Translate("characters.status");

    public string DeathDateLabel => Translate("characters.deathDate");

    public string NetworksLabel => Translate("characters.networks");

    public string KindLabel => Translate("characters.kind");

    public string InboxLabel => Translate("characters.inbox");

    public string InboxNameLabel => Translate("characters.inboxName");

    public string InboxLevelLabel => Translate("characters.inboxLevel");

    public string AddNetworkLabel => Translate("characters.addNetwork");

    public string NoDefaultNetworkNote => Translate("characters.noDefaultNetwork");

    public string NoNetworksNote => Translate("characters.noNetworksNote");

    public string ManyGroupNetworksWarning => Translate("characters.manyGroupNetworksWarning");

    public string ManyInboxesWarning => Translate("characters.manyInboxesWarning");

    public string QrIdentifierLabel => Translate("characters.qrIdentifier");

    public string SignInUserNameLabel => Translate("characters.signInUserName");

    public string StatsLabel => Translate("characters.stats");

    public string ShowArchivedStatsLabel => Translate("stats.showArchived");

    public string NewStatsLabel => Translate("characters.newStats");

    public string NewStatsHelp => Translate("characters.newStatsHelp");

    public string AddNewStatLabel => Translate("characters.addStat");

    public string RemoveLabel => Translate("skills.remove");

    public string StatNameLabel => Translate("stats.name");

    public string StatTypeLabel => Translate("stats.type");

    public string StatValueLabel => Translate("stats.value");

    public string CharacterTitle
    {
        get => _characterTitle;
        set => SetField(ref _characterTitle, value);
    }

    public string Species
    {
        get => _species;
        set => SetField(ref _species, value);
    }

    public string Gender
    {
        get => _gender;
        set => SetField(ref _gender, value);
    }

    public string CharacterType
    {
        get => _characterType;
        set => SetField(ref _characterType, value);
    }

    public string ExperiencePoints
    {
        get => _experiencePoints;
        set => SetField(ref _experiencePoints, value);
    }

    public RosterChoice? SelectedStatus
    {
        get => _selectedStatus;
        set
        {
            if (_selectedStatus == value)
            {
                return;
            }

            _selectedStatus = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDead));
        }
    }

    /// <summary>The skills or talents the last refused save names, or <see langword="null"/>.</summary>
    public string? AffectedNames
    {
        get => _affectedNames;
        internal set
        {
            if (_affectedNames == value)
            {
                return;
            }

            _affectedNames = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasAffectedNames));
        }
    }

    public bool HasAffectedNames => AffectedNames is not null;

    public bool IsDead => SelectedStatus?.Name == DeadStatus;

    public DateTimeOffset? DeathDate
    {
        get => _deathDate;
        set
        {
            if (_deathDate == value)
            {
                return;
            }

            _deathDate = value;
            OnPropertyChanged();
        }
    }

    public RosterChoice? SelectedKind
    {
        get => _selectedKind;
        set
        {
            if (_selectedKind == value)
            {
                return;
            }

            _selectedKind = value;
            OnPropertyChanged();
            Networks.SetNpc(IsNpc);
        }
    }

    private bool IsNpc => SelectedKind?.Name == NpcKind;

    public string QrIdentifier
    {
        get => _qrIdentifier;
        private set => SetField(ref _qrIdentifier, value);
    }

    /// <summary>The username of the character's sign-in credentials, when it has them.</summary>
    public string? SignInUserName
    {
        get => _signInUserName;
        private set
        {
            _signInUserName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSignInUserName));
        }
    }

    public bool HasSignInUserName => SignInUserName is not null;

    public bool ShowArchivedStats
    {
        get => _showArchivedStats;
        set
        {
            if (_showArchivedStats == value)
            {
                return;
            }

            _showArchivedStats = value;
            OnPropertyChanged();
            ShowStats();
        }
    }

    internal void SetCategorySuggestions(IEnumerable<string> species, IEnumerable<string> characterTypes)
    {
        ReplaceAll(SpeciesSuggestions, species);
        ReplaceAll(CharacterTypeSuggestions, characterTypes);
    }

    internal void EnableManageSkills(Func<Task> manageSkills)
    {
        _manageSkills = manageSkills;
        OnPropertyChanged(nameof(CanManageSkills));
        ManageSkillsCommand.NotifyCanExecuteChanged();
    }

    private void HandleManageSkillsFailure(Exception exception)
    {
        System.Diagnostics.Trace.TraceError("Unhandled talents and skills exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }

    /// <summary>
    /// Shows the networks: the saved character's, or for a new character the default network, with PC or NPC picked
    /// from <paramref name="newCharacterKind"/>.
    /// </summary>
    /// <param name="networks">Every network, including disabled ones.</param>
    internal void SetNetworks(IReadOnlyList<NetworkChoice> networks, CharacterProperties? character, string newCharacterKind)
    {
        _selectedKind = Kinds.FirstOrDefault(kind => kind.Name == (character?.Kind ?? newCharacterKind)) ?? (Kinds.Count > 0 ? Kinds[0] : null);
        OnPropertyChanged(nameof(SelectedKind));
        Networks.Load(networks, character, IsNpc);
    }

    internal void SetStats(IEnumerable<CharacterStatValueProperties> stats)
    {
        _statRows = stats
            .Select(stat => new CharacterStatRowViewModel(
                stat.StatId,
                stat.Name,
                stat.Type == NumberType,
                stat.IsArchived,
                stat.Type == NumberType
                    ? (stat.Number ?? 0).ToString(CultureInfo.CurrentCulture)
                    : stat.Text ?? string.Empty))
            .ToArray();
        ShowStats();
    }

    internal void Apply(CharacterProperties character)
    {
        Name = character.Name;
        CharacterTitle = character.Title ?? string.Empty;
        _shownSpecies = character.Species;
        _shownCharacterType = character.CharacterType;
        Species = character.Species?.Name ?? string.Empty;
        Gender = character.Gender ?? string.Empty;
        CharacterType = character.CharacterType?.Name ?? string.Empty;
        ExperiencePoints = character.ExperiencePoints.ToString(CultureInfo.CurrentCulture);
        SelectedStatus = Statuses.FirstOrDefault(status => status.Name == character.Status) ?? SelectedStatus;
        DeathDate = character.DeathDate is { } date
            ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;
        QrIdentifier = character.QrIdentifier;
        SignInUserName = character.SignInUserName;
        NewStats.Clear();
        SetStats(character.Stats);
    }

    /// <summary>
    /// Checks that experience points, inbox levels and Number stat values are whole numbers of 0 or more; otherwise
    /// shows a localized error and returns <see langword="false"/>.
    /// </summary>
    internal bool ValidateNumbers()
    {
        if (ParseNumber(ExperiencePoints) is null)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidExperiencePoints", Locale);
            return false;
        }

        if (!Networks.HasValidLevels)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidProtectionLevel", Locale);
            return false;
        }

        var statsValid = _statRows.All(row => StatValue(row.IsNumber, row.Value) is not null) &&
                         NewStats.All(row => StatValue(row.SelectedType?.Name == NumberType, row.Value) is not null);
        if (!statsValid)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidStatValue", Locale);
        }

        return statsValid;
    }

    /// <summary>Builds the request body; call <see cref="ValidateNumbers"/> first.</summary>
    internal JsonElement CreateBody(long? version)
    {
        var statValues = new JsonArray();
        foreach (var row in _statRows)
        {
            var value = StatValue(row.IsNumber, row.Value)!;
            value["statId"] = row.StatId;
            statValues.Add(value);
        }

        var newStats = new JsonArray();
        foreach (var row in NewStats)
        {
            var value = StatValue(row.SelectedType?.Name == NumberType, row.Value)!;
            value["name"] = row.Name;
            value["type"] = row.SelectedType?.Name;
            newStats.Add(value);
        }

        var body = new JsonObject
        {
            ["name"] = Name,
            ["title"] = Blank(CharacterTitle),
            ["species"] = Blank(Species),
            ["gender"] = Blank(Gender),
            ["characterType"] = Blank(CharacterType),
            ["experiencePoints"] = ParseNumber(ExperiencePoints),
            ["kind"] = SelectedKind?.Name,
            ["statValues"] = statValues,
            ["newStats"] = newStats
        };
        Networks.WriteBody(body);
        if (version is { } savedVersion)
        {
            body["version"] = savedVersion;
            body["status"] = SelectedStatus?.Name;
            body["deathDate"] = IsDead && DeathDate is { } date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
            body["speciesEntryId"] = UnchangedEntryId(_shownSpecies, Species);
            body["characterTypeEntryId"] = UnchangedEntryId(_shownCharacterType, CharacterType);
        }

        return JsonSerializer.SerializeToElement(body);
    }

    private protected override Task<bool> SubmitAsync() => _submit(this);

    private void ShowStats()
    {
        Stats.Clear();
        foreach (var row in _statRows.Where(row => ShowArchivedStats || !row.IsArchived))
        {
            Stats.Add(row);
        }
    }

    private static void ReplaceAll(ObservableCollection<string> collection, IEnumerable<string> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    private static JsonObject? StatValue(bool isNumber, string value)
    {
        if (!isNumber)
        {
            return new JsonObject { ["text"] = Blank(value) };
        }

        return (string.IsNullOrWhiteSpace(value) ? 0 : ParseNumber(value)) is { } number
            ? new JsonObject { ["number"] = number }
            : null;
    }

    private static int? ParseNumber(string value) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var number) ? number : null;

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>
    /// The entry the dialog loaded, while its name is unchanged, so the server keeps it even if it was renamed while
    /// the dialog was open; a changed name is looked up, or creates an entry.
    /// </summary>
    private static Guid? UnchangedEntryId(CategoryReferenceProperties? shown, string typed) =>
        shown is not null && typed == shown.Name ? shown.EntryId : null;

    private void SetField(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }
}
