using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.CharacterCategories;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// The talents and skills window of one character. Talents and skills are edited here and saved together; free
/// points follow every change. The server checks every rule again when saving.
/// </summary>
public sealed class CharacterSkillsViewModel : ScreenViewModel
{
    private const string GivesExtraTalentFlag = "givesExtraTalent";
    private const string SpeciesList = "species";
    private readonly string _href;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _resource;
    private Dictionary<Guid, TalentProperties> _talentCatalog = [];
    private Dictionary<Guid, SkillProperties> _skillCatalog = [];
    private string _characterName = string.Empty;
    private int _experiencePoints;
    private TalentChoice? _selectedNewTalent;
    private SkillOffer? _selectedNewSkill;
    private string? _affectedNames;
    private HashSet<Guid> _affectedIds = [];
    private int? _talentLimit;
    private Guid? _speciesId;
    private Guid? _characterTypeId;
    private CharacterBaselineProperties[] _baselines = [];
    private BaselineSkillProperties[] _baselineSkills = [];
    private bool _updateBaselines;

    internal CharacterSkillsViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        string apiBaseUrl,
        string locale,
        string href)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _href = href;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        AddTalentCommand = new DelegateCommand(AddTalent, () => CanEdit() && SelectedNewTalent is not null && HasRoomForTalent);
        UpdateBaselinesCommand = new DelegateCommand(UpdateBaselines, () => CanEdit() && HasOutOfDateBaselines);
        AddSkillCommand = new DelegateCommand(AddSkill, () => CanEdit() && SelectedNewSkill is not null);
        SaveCommand = new AsyncCommand(() => RunAsync(SaveAsync), HandleUnexpectedFailure, CanEdit);
        ReloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure, () => !IsBusy);
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
        Skills.CollectionChanged += (_, _) => RefreshTotals();
    }

    public event EventHandler? CloseRequested;

    public DelegateCommand AddTalentCommand { get; }

    public DelegateCommand AddSkillCommand { get; }

    /// <summary>
    /// Replaces the shown baseline talent and skills with the current ones of the character type and species; saving
    /// stores them.
    /// </summary>
    public DelegateCommand UpdateBaselinesCommand { get; }

    public AsyncCommand SaveCommand { get; }

    public AsyncCommand ReloadCommand { get; }

    public DelegateCommand CloseCommand { get; }

    /// <summary>Whether talents and skills were saved at least once while the window was open.</summary>
    public bool IsSaved { get; private set; }

    public ObservableCollection<CharacterTalentRowViewModel> Talents { get; } = [];

    public ObservableCollection<CharacterSkillRowViewModel> Skills { get; } = [];

    /// <summary>Unarchived talents the character does not have yet.</summary>
    public ObservableCollection<TalentChoice> AvailableTalents { get; } = [];

    /// <summary>Unarchived skills the character does not own yet, through each of its talents they belong to.</summary>
    public ObservableCollection<SkillOffer> AvailableSkills { get; } = [];

    public string Title => string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.title"), _characterName);

    /// <summary>
    /// One line per species whose baseline skills, or character type whose baseline talent, changed since the
    /// character stored them, for example "Species now gives: Logic ×2" or "Character type now gives: Piloting".
    /// </summary>
    public ObservableCollection<string> OutOfDateBaselines { get; } = [];

    public bool HasOutOfDateBaselines => OutOfDateBaselines.Count > 0;

    public string UpdateBaselinesLabel => Translate("characterSkills.updateBaselines");

    public string TalentsLabel => Translate("characterSkills.talents");

    /// <summary>Picked talents that are not baseline talents; only these count against the limit.</summary>
    public int CountedTalents => Talents.Count(talent => talent.IsPicked && !talent.IsBaseline);

    /// <summary>One more talent per purchase, and per baseline count, of a skill that gives an extra talent.</summary>
    public int ExtraTalents =>
        Skills.Where(skill => GivesExtraTalent(skill.SkillId)).Sum(skill => skill.ParsedCount ?? 1) +
        _baselineSkills.Where(skill => GivesExtraTalent(skill.SkillId)).Sum(skill => skill.Count);

    /// <summary>The baseline skills the species gives, one line each, such as "Nerve pinch ×2 (Baseline)".</summary>
    public ObservableCollection<string> BaselineSkills { get; } = [];

    public bool HasBaselineSkills => BaselineSkills.Count > 0;

    /// <summary>"Baseline skills from {species}".</summary>
    public string BaselineSkillsLabel => string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.baselineSkillsFrom"),
        _baselines.FirstOrDefault(baseline => baseline.List == SpeciesList)?.EntryName);

    /// <summary>"Talents: {counted} of {limit with extra talents}", or the count with "no limit".</summary>
    public string TalentLimitText => _talentLimit is { } limit
        ? string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.talentCount"), CountedTalents, limit + ExtraTalents)
        : string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.talentCountNoLimit"), CountedTalents);

    public string? ExtraTalentsText => ExtraTalents switch
    {
        0 => null,
        1 => Translate("characterSkills.extraTalent"),
        var extra => string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.extraTalents"), extra)
    };

    public bool HasExtraTalents => ExtraTalentsText is not null;

    public bool IsOverTalentLimit => _talentLimit is { } limit && CountedTalents > limit + ExtraTalents;

    public string OverTalentLimitText => Translate("characterSkills.overTalentLimit");

    private bool HasRoomForTalent => _talentLimit is not { } limit || CountedTalents < limit + ExtraTalents;

    public string NewTalentLabel => Translate("characterSkills.newTalent");

    public string AddTalentLabel => Translate("characterSkills.addTalent");

    public string SkillsLabel => Translate("characterSkills.skills");

    public string NewSkillLabel => Translate("characterSkills.newSkill");

    public string AddSkillLabel => Translate("characterSkills.addSkill");

    public string BoughtThroughLabel => Translate("characterSkills.boughtThrough");

    public string CountLabel => Translate("characterSkills.count");

    public string SpecificsLabel => Translate("characterSkills.specifics");

    public string RemoveLabel => Translate("skills.remove");

    public string SaveLabel => Translate("common.save");

    public string ReloadLabel => Translate("common.retry");

    public string CloseLabel => Translate("common.close");

    public string? NoTalentsText => Talents.Count == 0 ? Translate("characterSkills.noTalents") : null;

    public bool HasNoTalents => NoTalentsText is not null;

    public string ExperiencePointsText =>
        string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.experiencePoints"), _experiencePoints);

    /// <summary>
    /// Experience points minus the cost of each skill times its typed purchases; purchases that are not a whole
    /// number of 1 or more count as one.
    /// </summary>
    public long FreePoints => _experiencePoints - Skills.Sum(skill => (long)skill.Cost * (skill.ParsedCount ?? 1));

    public string FreePointsText => string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.freePoints"), FreePoints);

    public bool HasNegativeFreePoints => FreePoints < 0;

    public string NegativeFreePointsText => Translate("characterSkills.negativeFreePoints");

    /// <summary>
    /// The skills or talents the last save error is about, with the prerequisites they miss, or <see langword="null"/>.
    /// </summary>
    public string? AffectedNames
    {
        get => _affectedNames;
        private set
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

    public TalentChoice? SelectedNewTalent
    {
        get => _selectedNewTalent;
        set
        {
            if (_selectedNewTalent == value)
            {
                return;
            }

            _selectedNewTalent = value;
            OnPropertyChanged();
            AddTalentCommand.NotifyCanExecuteChanged();
        }
    }

    public SkillOffer? SelectedNewSkill
    {
        get => _selectedNewSkill;
        set
        {
            if (_selectedNewSkill == value)
            {
                return;
            }

            _selectedNewSkill = value;
            OnPropertyChanged();
            AddSkillCommand.NotifyCanExecuteChanged();
        }
    }

    public override Task LoadAsync() => RunAsync(LoadCoreAsync);

    private protected override void OnLocaleChanged() => _reloadCommand.Execute(null);

    private protected override void NotifyCommandsChanged()
    {
        AddTalentCommand.NotifyCanExecuteChanged();
        AddSkillCommand.NotifyCanExecuteChanged();
        UpdateBaselinesCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        ReloadCommand.NotifyCanExecuteChanged();
    }

    private bool CanEdit() => CanWrite && !IsBusy && _resource is not null;

    private async Task LoadCoreAsync()
    {
        var resource = await GetAsync(_href);
        var talents = await GetWithArchivedAsync(resource, SirenRelations.Talents);
        var skills = await GetWithArchivedAsync(resource, SirenRelations.Skills);
        _talentCatalog = (talents.Entities ?? [])
            .Select(entity => SirenProperties.Read<TalentProperties>(entity.Properties))
            .ToDictionary(talent => talent.TalentId);
        _skillCatalog = (skills.Entities ?? [])
            .Select(entity => SirenProperties.Read<SkillProperties>(entity.Properties))
            .ToDictionary(skill => skill.SkillId);
        Apply(resource);
        IsLoaded = true;
    }

    private async Task<SirenEntity> GetWithArchivedAsync(SirenEntity resource, string relation)
    {
        var collection = await GetAsync(resource.FindLinkHref(relation) ?? throw MissingAction());
        return await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
    }

    private void Apply(SirenEntity resource)
    {
        _resource = resource;
        CanWrite = resource.FindAction("save-character-skills") is not null;
        var saved = SirenProperties.Read<CharacterSkillsProperties>(resource.Properties);
        _characterName = saved.CharacterName;
        _experiencePoints = saved.ExperiencePoints;
        _talentLimit = saved.TalentLimit;
        _speciesId = saved.SpeciesId;
        _characterTypeId = saved.CharacterTypeId;
        _baselines = [.. saved.Baselines];
        _updateBaselines = false;
        ClearRefusal();
        ReplaceAll(Talents, saved.Talents.Select(talent =>
            NewTalentRow(talent.TalentId, talent.Name, talent.IsArchived, talent.IsPicked, talent.IsBaseline)));
        ShowBaselineSkills([.. saved.BaselineSkills ?? []]);
        ShowOutOfDateBaselines();
        ReplaceAll(Skills, saved.Skills.Select(skill => NewSkillRow(
            skill.SkillId, skill.Name, skill.IsArchived, skill.Cost, skill.Count,
            skill.IsMultiPurchase || skill.Count > 1, skill.Specifics, skill.TalentId)));
        OnPropertyChanged(nameof(Title));
        RefreshChoices();
    }

    private CharacterTalentRowViewModel NewTalentRow(Guid talentId, string name, bool isArchived, bool isPicked, bool isBaseline) =>
        new(talentId,
            isBaseline ? $"{Tagged(name, isArchived)} {Translate("characterSkills.baselineTag")}" : Tagged(name, isArchived),
            isPicked,
            isBaseline,
            RemoveTalent,
            row => CanEdit() && Skills.All(skill => skill.SelectedTalent?.TalentId != row.TalentId))
        {
            IsAffected = _affectedIds.Contains(talentId)
        };

    private CharacterTalentRowViewModel CatalogTalentRow(Guid talentId, bool isPicked, bool isBaseline) =>
        _talentCatalog.TryGetValue(talentId, out var talent)
            ? NewTalentRow(talentId, talent.Name, talent.IsArchived, isPicked, isBaseline)
            : NewTalentRow(talentId, talentId.ToString("D"), isArchived: false, isPicked, isBaseline);

    private void ShowOutOfDateBaselines()
    {
        ReplaceAll(OutOfDateBaselines, _updateBaselines
            ? []
            : _baselines.Where(baseline => baseline.IsOutOfDate).Select(OutOfDateText));
        OnPropertyChanged(nameof(HasOutOfDateBaselines));
        UpdateBaselinesCommand.NotifyCanExecuteChanged();
    }

    private string OutOfDateText(CharacterBaselineProperties baseline)
    {
        if (baseline.List == SpeciesList)
        {
            return baseline.CurrentSkills is { Count: > 0 } skills
                ? string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.speciesNowGives"),
                    string.Join(", ", skills.Select(BaselineSkillName)))
                : Translate("characterSkills.speciesNowGivesNone");
        }

        return baseline.CurrentTalentId is { } current
            ? string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.characterTypeNowGives"), Choice(current).Title)
            : Translate("characterSkills.characterTypeNowGivesNone");
    }

    /// <summary>"Name", or "Name ×count" for a count above 1.</summary>
    private string BaselineSkillName(BaselineSkillProperties skill) =>
        skill.Count > 1
            ? string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.baselineSkillCount"), skill.Name, skill.Count)
            : skill.Name;

    private void ShowBaselineSkills(BaselineSkillProperties[] skills)
    {
        _baselineSkills = skills;
        ReplaceAll(BaselineSkills, skills.Select(skill =>
            $"{Tagged(BaselineSkillName(skill), skill.IsArchived)} {Translate("characterSkills.baselineTag")}"));
        OnPropertyChanged(nameof(HasBaselineSkills));
        OnPropertyChanged(nameof(BaselineSkillsLabel));
    }

    private bool GivesExtraTalent(Guid skillId) =>
        _skillCatalog.TryGetValue(skillId, out var skill) && skill.GameFlags.Contains(GivesExtraTalentFlag);

    /// <summary>
    /// Swaps the stored baseline talent and skills for the current ones, the talent listed first as the server lists
    /// it. A talent that was also picked stays as picked; a skill bought through a lost baseline talent keeps it until
    /// moved, and the server refuses the save until then.
    /// </summary>
    private void UpdateBaselines()
    {
        ShowBaselineSkills([.. _baselines.FirstOrDefault(baseline => baseline.List == SpeciesList)?.CurrentSkills ?? _baselineSkills]);
        var picked = Talents.Where(row => row.IsPicked).Select(row => row.TalentId).ToList();
        var current = _baselines.Select(baseline => baseline.CurrentTalentId).OfType<Guid>().Distinct().ToList();
        var rows = current
            .Select(talentId => CatalogTalentRow(talentId, picked.Contains(talentId), isBaseline: true))
            .Concat(picked
                .Where(talentId => !current.Contains(talentId))
                .Select(talentId => CatalogTalentRow(talentId, isPicked: true, isBaseline: false)))
            .ToList();
        _updateBaselines = true;
        ReplaceAll(Talents, rows);
        ShowOutOfDateBaselines();
        RefreshChoices();
    }

    private CharacterSkillRowViewModel NewSkillRow(
        Guid skillId,
        string name,
        bool isArchived,
        int cost,
        int count,
        bool canChangeCount,
        string? specifics,
        Guid talentId)
    {
        var row = new CharacterSkillRowViewModel(
            skillId,
            Tagged(name, isArchived),
            string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.cost"), cost),
            cost,
            count,
            canChangeCount,
            specifics,
            RemoveSkill)
        {
            IsAffected = _affectedIds.Contains(skillId)
        };
        row.SetTalentChoices([Choice(talentId)]);
        row.PropertyChanged += OnSkillRowChanged;
        return row;
    }

    private void OnSkillRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CharacterSkillRowViewModel.Count))
        {
            RefreshTotals();
        }
        else if (e.PropertyName == nameof(CharacterSkillRowViewModel.SelectedTalent))
        {
            NotifyTalentRemovals();
        }
    }

    private void AddTalent()
    {
        var talent = SelectedNewTalent ?? throw MissingAction();
        Talents.Add(CatalogTalentRow(talent.TalentId, isPicked: true, isBaseline: false));
        RefreshChoices();
    }

    private void RemoveTalent(CharacterTalentRowViewModel row)
    {
        Talents.Remove(row);
        RefreshChoices();
    }

    private void AddSkill()
    {
        var offer = SelectedNewSkill ?? throw MissingAction();
        var skill = _skillCatalog[offer.SkillId];
        Skills.Add(NewSkillRow(skill.SkillId, skill.Name, isArchived: false, skill.Cost, 1, skill.IsMultiPurchase, null, offer.TalentId));
        RefreshChoices();
    }

    private void RemoveSkill(CharacterSkillRowViewModel row)
    {
        Skills.Remove(row);
        RefreshChoices();
    }

    /// <summary>
    /// Rebuilds the talents and skills on offer, and each skill's talent choices: the character's talents, picked or
    /// baseline, the skill belongs to, plus the talent it is bought through even when the character no longer has it.
    /// Offers are checked against the rows shown, saved or not, so adding a prerequisite clears the mark on what needs it.
    /// </summary>
    private void RefreshChoices()
    {
        var ownedTalents = Talents.Select(talent => talent.TalentId).ToHashSet();
        var baselineSkills = _baselineSkills.Select(skill => skill.SkillId).ToHashSet();
        var ownedSkills = Skills.Select(skill => skill.SkillId)
            .Concat(_skillCatalog.Values
                .Where(skill => !skill.IsMultiPurchase && baselineSkills.Contains(skill.SkillId))
                .Select(skill => skill.SkillId))
            .ToHashSet();
        var skillsForPrerequisites = Skills.Select(skill => skill.SkillId).Concat(baselineSkills).ToHashSet();
        foreach (var row in Skills)
        {
            var current = row.SelectedTalent?.TalentId;
            var choices = Talents
                .Where(talent => talent.TalentId == current || BelongsTo(row.SkillId, talent.TalentId))
                .Select(talent => talent.TalentId);
            row.SetTalentChoices((current is { } kept && !ownedTalents.Contains(kept) ? choices.Append(kept) : choices)
                .Select(Choice));
        }

        ReplaceAll(AvailableTalents, _talentCatalog.Values
            .Where(talent => !talent.IsArchived && !ownedTalents.Contains(talent.TalentId))
            .OrderBy(talent => talent.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(talent => NewTalentOffer(talent, missesRequirements: !MeetsRequirements(talent, ownedTalents))));
        ReplaceAll(AvailableSkills, Talents
            .SelectMany(talent => _skillCatalog.Values
                .Where(skill => !skill.IsArchived && !ownedSkills.Contains(skill.SkillId) && skill.TalentIds.Contains(talent.TalentId))
                .Select(skill => Offer(skill, talent.TalentId, !AreMet(skill.PrerequisiteGroups, skillsForPrerequisites))))
            .OrderBy(offer => offer.Title, StringComparer.CurrentCultureIgnoreCase));
        SelectedNewTalent = AvailableTalents.FirstOrDefault();
        SelectedNewSkill = AvailableSkills.FirstOrDefault();
        OnPropertyChanged(nameof(NoTalentsText));
        OnPropertyChanged(nameof(HasNoTalents));
        AddTalentCommand.NotifyCanExecuteChanged();
        AddSkillCommand.NotifyCanExecuteChanged();
        NotifyTalentRemovals();
        RefreshTotals();
    }

    private bool BelongsTo(Guid skillId, Guid talentId) =>
        _skillCatalog.TryGetValue(skillId, out var skill) && skill.TalentIds.Contains(talentId);

    private TalentChoice Choice(Guid talentId)
    {
        var name = _talentCatalog.TryGetValue(talentId, out var talent) ? talent.Name : talentId.ToString("D");
        return new TalentChoice(talentId, Tagged(name, talent?.IsArchived ?? false));
    }

    private bool MeetsRequirements(TalentProperties talent, HashSet<Guid> ownedTalents) =>
        IsAllowed(talent.SpeciesIds, _speciesId) &&
        IsAllowed(talent.CharacterTypeIds, _characterTypeId) &&
        AreMet(talent.PrerequisiteGroups, ownedTalents);

    /// <summary>An empty list sets no requirement.</summary>
    private static bool IsAllowed(IReadOnlyList<Guid> allowed, Guid? entryId) =>
        allowed.Count == 0 || (entryId is { } id && allowed.Contains(id));

    /// <summary>Every group is needed; any one of its entries meets a group.</summary>
    private static bool AreMet(IReadOnlyList<IReadOnlyList<Guid>> groups, HashSet<Guid> owned) =>
        groups.All(group => group.Any(owned.Contains));

    private TalentChoice NewTalentOffer(TalentProperties talent, bool missesRequirements) =>
        new(talent.TalentId, OfferTitle(talent.Name, missesRequirements), missesRequirements);

    private SkillOffer Offer(SkillProperties skill, Guid talentId, bool missesRequirements)
    {
        var name = string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.offer"),
            skill.Name, _talentCatalog[talentId].Name, skill.Cost);
        return new SkillOffer(skill.SkillId, talentId, OfferTitle(name, missesRequirements), missesRequirements);
    }

    /// <summary>Says in words what the red colour shows, for people who cannot see it.</summary>
    private string OfferTitle(string name, bool missesRequirements) =>
        missesRequirements ? $"{name} {Translate("characterSkills.requirementsNotMetTag")}" : name;

    private string Tagged(string name, bool isArchived) =>
        isArchived ? $"{name} {Translate("skills.archivedTag")}" : name;

    private void NotifyTalentRemovals()
    {
        foreach (var talent in Talents)
        {
            talent.RemoveCommand.NotifyCanExecuteChanged();
        }
    }

    private void RefreshTotals()
    {
        OnPropertyChanged(nameof(ExperiencePointsText));
        OnPropertyChanged(nameof(FreePoints));
        OnPropertyChanged(nameof(FreePointsText));
        OnPropertyChanged(nameof(HasNegativeFreePoints));
        OnPropertyChanged(nameof(CountedTalents));
        OnPropertyChanged(nameof(ExtraTalents));
        OnPropertyChanged(nameof(TalentLimitText));
        OnPropertyChanged(nameof(ExtraTalentsText));
        OnPropertyChanged(nameof(HasExtraTalents));
        OnPropertyChanged(nameof(IsOverTalentLimit));
        AddTalentCommand.NotifyCanExecuteChanged();
    }

    private void ClearRefusal()
    {
        AffectedNames = null;
        MarkAffected([]);
    }

    private void ShowRefusal(ManagementApiException failure)
    {
        AffectedNames = ChangeRefusal.AffectedNames(failure, Translate);
        MarkAffected([.. failure.AffectedEntries.Select(entry => entry.EntryId)]);
    }

    private void MarkAffected(HashSet<Guid> entryIds)
    {
        _affectedIds = entryIds;
        foreach (var skill in Skills)
        {
            skill.IsAffected = entryIds.Contains(skill.SkillId);
        }

        foreach (var talent in Talents)
        {
            talent.IsAffected = entryIds.Contains(talent.TalentId);
        }
    }

    private async Task SaveAsync()
    {
        ClearRefusal();
        if (Skills.Any(skill => skill.ParsedCount is null))
        {
            StatusMessage = Localizer.TranslateApiError("errors.invalidPurchaseCount", Locale);
            return;
        }

        var resource = _resource ?? throw MissingAction();
        var action = resource.FindAction("save-character-skills") ?? throw MissingAction();
        try
        {
            Apply(await SubmitAsync(action, CreateBody(SirenProperties.Read<CharacterSkillsProperties>(resource.Properties).Version)));
        }
        catch (ManagementApiException failure)
        {
            ShowRefusal(failure);
            throw;
        }

        IsSaved = true;
        StatusMessage = Translate("actions.completed");
    }

    private JsonElement CreateBody(long version)
    {
        var skills = new JsonArray();
        foreach (var row in Skills)
        {
            skills.Add(new JsonObject
            {
                ["skillId"] = row.SkillId,
                ["talentId"] = row.SelectedTalent?.TalentId,
                ["count"] = row.ParsedCount,
                ["specifics"] = string.IsNullOrWhiteSpace(row.Specifics) ? null : row.Specifics
            });
        }

        var talentIds = new JsonArray();
        foreach (var talent in Talents.Where(talent => talent.IsPicked))
        {
            talentIds.Add(talent.TalentId);
        }

        return JsonSerializer.SerializeToElement(new JsonObject
        {
            ["version"] = version,
            ["talentIds"] = talentIds,
            ["skills"] = skills,
            ["updateBaselines"] = _updateBaselines
        });
    }
}
