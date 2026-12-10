using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.CharacterCategories;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <summary>
/// The talents and skills screen. It follows only the links and actions the API advertises, so readers see
/// no change commands and the server still authorizes and validates every change.
/// </summary>
public sealed class TalentCatalogViewModel : ScreenViewModel
{
    private readonly ICatalogDialogService _dialogs;
    private readonly string _talentsHref;
    private readonly AsyncCommand _loadSkillsCommand;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _talentCollection;
    private TalentListItem? _selectedTalent;
    private SkillListItem? _selectedSkill;
    private bool _showArchivedTalents;
    private bool _showArchivedSkills;
    private int _skillsLoadGeneration;
    private int _talentsLoadGeneration;

    public TalentCatalogViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        ICatalogDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string talentsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _talentsHref = talentsHref;
        _loadSkillsCommand = new AsyncCommand(() => RunAsync(LoadSkillsCoreAsync), HandleUnexpectedFailure);
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        NewTalentCommand = new AsyncCommand(() => RunAsync(CreateTalentAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        EditTalentCommand = new AsyncCommand(() => RunAsync(EditTalentAsync), HandleUnexpectedFailure, CanChangeSelectedTalent);
        ToggleTalentArchiveCommand = new AsyncCommand(() => RunAsync(ToggleTalentArchiveAsync), HandleUnexpectedFailure, CanChangeSelectedTalent);
        NewSkillCommand = new AsyncCommand(() => RunAsync(CreateSkillAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        EditSkillCommand = new AsyncCommand(() => RunAsync(EditSkillAsync), HandleUnexpectedFailure, CanChangeSelectedSkill);
        ToggleSkillArchiveCommand = new AsyncCommand(() => RunAsync(ToggleSkillArchiveAsync), HandleUnexpectedFailure, CanChangeSelectedSkill);
    }

    public AsyncCommand NewTalentCommand { get; }

    public AsyncCommand EditTalentCommand { get; }

    public AsyncCommand ToggleTalentArchiveCommand { get; }

    public AsyncCommand NewSkillCommand { get; }

    public AsyncCommand EditSkillCommand { get; }

    public AsyncCommand ToggleSkillArchiveCommand { get; }

    public ObservableCollection<TalentListItem> Talents { get; } = [];

    public ObservableCollection<SkillListItem> Skills { get; } = [];

    public TalentListItem? SelectedTalent
    {
        get => _selectedTalent;
        set
        {
            if (_selectedTalent == value)
            {
                return;
            }

            _selectedTalent = value;
            NotifySelectedTalentChanged();
            SelectedSkill = null;
            _loadSkillsCommand.Execute(null);
        }
    }

    public SkillListItem? SelectedSkill
    {
        get => _selectedSkill;
        set
        {
            if (_selectedSkill == value)
            {
                return;
            }

            _selectedSkill = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SkillArchiveLabel));
            EditSkillCommand.NotifyCanExecuteChanged();
            ToggleSkillArchiveCommand.NotifyCanExecuteChanged();
        }
    }

    public bool ShowArchivedTalents
    {
        get => _showArchivedTalents;
        set
        {
            if (_showArchivedTalents == value)
            {
                return;
            }

            _showArchivedTalents = value;
            OnPropertyChanged();
            _reloadCommand.Execute(null);
        }
    }

    public bool ShowArchivedSkills
    {
        get => _showArchivedSkills;
        set
        {
            if (_showArchivedSkills == value)
            {
                return;
            }

            _showArchivedSkills = value;
            OnPropertyChanged();
            _loadSkillsCommand.Execute(null);
        }
    }

    public string TalentsHeading => Translate("skills.talents");

    public string SkillsHeading => Translate("skills.skills");

    public string ShowArchivedLabel => Translate("skills.showArchived");

    public string NewLabel => Translate("skills.new");

    public string EditLabel => Translate("skills.edit");

    public string TalentArchiveLabel => Translate(SelectedTalent?.IsArchived == true ? "skills.unarchive" : "skills.archive");

    public string SkillArchiveLabel => Translate(SelectedSkill?.IsArchived == true ? "skills.unarchive" : "skills.archive");

    public string? TalentsPlaceholder => Talents.Count == 0 ? Translate("common.noResults") : null;

    public string? SkillsPlaceholder => SelectedTalent is null
        ? Translate("skills.selectTalent")
        : Skills.Count == 0 ? Translate("common.noResults") : null;

    public bool HasTalentsPlaceholder => TalentsPlaceholder is not null;

    public bool HasSkillsPlaceholder => SkillsPlaceholder is not null;

    public override Task LoadAsync() => RunAsync(LoadTalentsCoreAsync);

    private protected override void OnLocaleChanged()
    {
        OnLabelsChanged();
        _reloadCommand.Execute(null);
    }

    private async Task LoadTalentsCoreAsync()
    {
        var generation = ++_talentsLoadGeneration;
        var collection = await GetCollectionAsync(_talentsHref, ShowArchivedTalents);
        if (generation != _talentsLoadGeneration)
        {
            return;
        }

        _talentCollection = collection;
        IsLoaded = true;
        CanWrite = collection.FindAction("create-talent") is not null;
        var items = (collection.Entities ?? []).Select(ToTalentItem).ToArray();
        var selectedId = SelectedTalent?.TalentId;
        ReplaceAll(Talents, items);
        OnPropertyChanged(nameof(TalentsPlaceholder));
        OnPropertyChanged(nameof(HasTalentsPlaceholder));
        _selectedTalent = items.FirstOrDefault(item => item.TalentId == selectedId);
        NotifySelectedTalentChanged();
        await LoadSkillsCoreAsync();
    }

    private async Task LoadSkillsCoreAsync()
    {
        var generation = ++_skillsLoadGeneration;
        SkillListItem[] items = [];
        if (SelectedTalent is { } talent)
        {
            var collection = await GetCollectionAsync(talent.SkillsHref, ShowArchivedSkills);
            if (generation != _skillsLoadGeneration)
            {
                return;
            }

            items = (collection.Entities ?? []).Select(ToSkillItem).ToArray();
        }

        var selectedId = SelectedSkill?.SkillId;
        ReplaceAll(Skills, items);
        SelectedSkill = items.FirstOrDefault(item => item.SkillId == selectedId);
        OnPropertyChanged(nameof(SkillsPlaceholder));
        OnPropertyChanged(nameof(HasSkillsPlaceholder));
    }

    private async Task CreateTalentAsync()
    {
        var action = _talentCollection?.FindAction("create-talent") ?? throw MissingAction();
        var choices = await LoadTalentChoicesAsync(null);
        var editor = new TalentEditorViewModel(
            Localizer,
            Locale,
            "skills.newTalent",
            choices,
            editor => SubmitEditorAsync(editor, () => SubmitAsync(action, editor.CreateRequestBody(null)), null));
        await _dialogs.ShowTalentEditorAsync(editor);
        await ReloadAfterSaveAsync(editor);
    }

    private async Task EditTalentAsync()
    {
        var href = SelectedTalent?.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var action = resource.FindAction("update-talent") ?? throw MissingAction();
        var talent = SirenProperties.Read<TalentProperties>(resource.Properties);
        var version = talent.Version;
        var choices = await LoadTalentChoicesAsync(talent);
        var editor = new TalentEditorViewModel(
            Localizer,
            Locale,
            "skills.editTalent",
            choices,
            editor => SubmitEditorAsync(
                editor,
                () => SubmitAsync(action, editor.CreateRequestBody(version)),
                async () =>
                {
                    var latest = SirenProperties.Read<TalentProperties>((await GetAsync(href)).Properties);
                    var latestChoices = await LoadTalentChoicesAsync(latest);
                    version = latest.Version;
                    editor.ReplaceChoices(latestChoices);
                    ApplyTalent(editor, latest);
                }));
        ApplyTalent(editor, talent);
        await _dialogs.ShowTalentEditorAsync(editor);
        await ReloadAfterSaveAsync(editor);
    }

    private async Task CreateSkillAsync()
    {
        Guid[] defaultTalents = SelectedTalent is { IsArchived: false } talent ? [talent.TalentId] : [];
        var choices = await LoadSkillChoicesAsync(null, defaultTalents);
        var action = choices.AllSkills.FindAction("create-skill") ?? throw MissingAction();
        var editor = new SkillEditorViewModel(
            Localizer,
            Locale,
            "skills.newSkill",
            choices.Choices,
            editor => SubmitSkillAsync(editor, action, () => null, null));
        await _dialogs.ShowSkillEditorAsync(editor);
        await ReloadAfterSaveAsync(editor);
    }

    private async Task EditSkillAsync()
    {
        var href = SelectedSkill?.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var action = resource.FindAction("update-skill") ?? throw MissingAction();
        var skill = SirenProperties.Read<SkillProperties>(resource.Properties);
        var version = skill.Version;
        var choices = await LoadSkillChoicesAsync(skill, skill.TalentIds);
        var editor = new SkillEditorViewModel(
            Localizer,
            Locale,
            "skills.editSkill",
            choices.Choices,
            editor => SubmitSkillAsync(
                editor,
                action,
                () => version,
                async () =>
                {
                    var latest = SirenProperties.Read<SkillProperties>((await GetAsync(href)).Properties);
                    var latestChoices = await LoadSkillChoicesAsync(latest, latest.TalentIds);
                    version = latest.Version;
                    editor.ReplaceChoices(latestChoices.Choices);
                    ApplySkill(editor, latest);
                }));
        ApplySkill(editor, skill);
        await _dialogs.ShowSkillEditorAsync(editor);
        await ReloadAfterSaveAsync(editor);
    }

    private Task<bool> SubmitSkillAsync(
        SkillEditorViewModel editor,
        SirenAction action,
        Func<long?> version,
        Func<Task>? reloadAfterConflict) =>
        editor.TryCreateRequestBody(version(), out var body)
            ? SubmitEditorAsync(editor, () => SubmitAsync(action, body), reloadAfterConflict)
            : Task.FromResult(false);

    private async Task ToggleTalentArchiveAsync()
    {
        var href = SelectedTalent?.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var talent = SirenProperties.Read<TalentProperties>(resource.Properties);
        await ToggleArchiveAsync(resource, "talent", talent.Name, talent.IsArchived);
    }

    private async Task ToggleSkillArchiveAsync()
    {
        var href = SelectedSkill?.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var skill = SirenProperties.Read<SkillProperties>(resource.Properties);
        await ToggleArchiveAsync(resource, "skill", skill.Name, skill.IsArchived);
    }

    private async Task ToggleArchiveAsync(SirenEntity resource, string kind, string name, bool isArchived)
    {
        var verb = isArchived ? "unarchive" : "archive";
        var action = resource.FindAction($"{verb}-{kind}") ?? throw MissingAction();
        var messageKey = $"skills.confirm{char.ToUpperInvariant(verb[0])}{verb[1..]}{char.ToUpperInvariant(kind[0])}{kind[1..]}";
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate(messageKey), name),
            Translate($"skills.{verb}"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        await SubmitAsync(action, null);
        await LoadTalentsCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    private async Task<(SirenEntity AllSkills, SkillEditorChoices Choices)> LoadSkillChoicesAsync(
        SkillProperties? skill,
        IReadOnlyCollection<Guid> assignedTalentIds)
    {
        var talents = await GetCollectionAsync(_talentsHref, includeArchived: true);
        var allSkills = await GetCollectionAsync(talents.FindLinkHref(SirenRelations.Skills) ?? throw MissingAction(), includeArchived: true);
        var cardFlags = SirenProperties.Read<CardFlagCollectionProperties>(
            (await GetAsync(allSkills.FindLinkHref(SirenRelations.CardFlags) ?? throw MissingAction())).Properties).CardFlags;
        var gameFlags = SirenProperties.Read<SkillCollectionProperties>(allSkills.Properties).GameFlags;
        var talentOptions = (talents.Entities ?? [])
            .Select(entity => SirenProperties.Read<TalentProperties>(entity.Properties))
            .Where(talent => !talent.IsArchived || assignedTalentIds.Contains(talent.TalentId))
            .Select(talent => new SelectableOption(
                talent.TalentId.ToString("D"),
                DisplayName(talent.Name, talent.IsArchived),
                assignedTalentIds.Contains(talent.TalentId)))
            .ToArray();
        var candidates = (allSkills.Entities ?? [])
            .Select(entity => SirenProperties.Read<SkillProperties>(entity.Properties))
            .Where(candidate => candidate.SkillId != skill?.SkillId)
            .Select(candidate => ToCandidate(candidate.SkillId, candidate.Name, candidate.IsArchived))
            .ToArray();
        return (allSkills, new SkillEditorChoices(
            talentOptions,
            gameFlags.Select(flag => new SelectableOption(flag.Name, flag.Title)).ToArray(),
            cardFlags.Select(flag => new SelectableOption(flag.CardFlagId.ToString("D"), flag.Name)).ToArray(),
            candidates));
    }

    /// <summary>
    /// Species and character types not archived, plus the archived ones the talent already requires; every other
    /// talent, archived ones included, as a possible talent prerequisite.
    /// </summary>
    private async Task<TalentEditorChoices> LoadTalentChoicesAsync(TalentProperties? talent)
    {
        var talents = await GetCollectionAsync(_talentsHref, includeArchived: true);
        var species = await LoadCategoryCandidatesAsync(talents, SirenRelations.Species, talent?.SpeciesIds ?? [],
            "characterCategories.speciesArchivedTag");
        var characterTypes = await LoadCategoryCandidatesAsync(talents, SirenRelations.CharacterTypes, talent?.CharacterTypeIds ?? [],
            "characterCategories.characterTypeArchivedTag");
        var candidates = (talents.Entities ?? [])
            .Select(entity => SirenProperties.Read<TalentProperties>(entity.Properties))
            .Where(candidate => candidate.TalentId != talent?.TalentId)
            .Select(candidate => ToCandidate(candidate.TalentId, candidate.Name, candidate.IsArchived))
            .ToArray();
        return new TalentEditorChoices(species, characterTypes, candidates);
    }

    private async Task<PrerequisiteCandidate[]> LoadCategoryCandidatesAsync(
        SirenEntity talents,
        string relation,
        IReadOnlyCollection<Guid> requiredIds,
        string archivedTagKey)
    {
        var entries = await GetCollectionAsync(talents.FindLinkHref(relation) ?? throw MissingAction(), includeArchived: true);
        return (entries.Entities ?? [])
            .Select(entity => SirenProperties.Read<CharacterCategoryProperties>(entity.Properties))
            .Where(entry => !entry.IsArchived || requiredIds.Contains(entry.EntryId))
            .Select(entry => new PrerequisiteCandidate(entry.EntryId, entry.Name, entry.IsArchived,
                entry.IsArchived ? $"{entry.Name} {Translate(archivedTagKey)}" : entry.Name))
            .ToArray();
    }

    private static void ApplyTalent(TalentEditorViewModel editor, TalentProperties talent)
    {
        editor.Name = talent.Name;
        editor.Description = talent.Description ?? string.Empty;
        SelectOnly(editor.Species, talent.SpeciesIds.Select(id => id.ToString("D")));
        SelectOnly(editor.CharacterTypes, talent.CharacterTypeIds.Select(id => id.ToString("D")));
        editor.Prerequisites.Load(talent.PrerequisiteGroups);
    }

    private static void ApplySkill(SkillEditorViewModel editor, SkillProperties skill)
    {
        editor.Name = skill.Name;
        editor.Description = skill.Description ?? string.Empty;
        editor.Cost = skill.Cost;
        editor.IsMultiPurchase = skill.IsMultiPurchase;
        editor.IsAdvanced = skill.IsAdvanced;
        editor.NewCardFlagNames = string.Empty;
        SelectOnly(editor.Talents, skill.TalentIds.Select(id => id.ToString("D")));
        SelectOnly(editor.GameFlags, skill.GameFlags);
        SelectOnly(editor.CardFlags, skill.CardFlagIds.Select(id => id.ToString("D")));
        editor.Prerequisites.Load(skill.PrerequisiteGroups);
    }

    private static void SelectOnly(IEnumerable<SelectableOption> options, IEnumerable<string> values)
    {
        var selected = values.ToHashSet(StringComparer.Ordinal);
        foreach (var option in options)
        {
            option.IsSelected = selected.Contains(option.Value);
        }
    }

    private async Task ReloadAfterSaveAsync(CatalogEditorViewModel editor)
    {
        if (!editor.IsSaved)
        {
            return;
        }

        await LoadTalentsCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    private async Task<SirenEntity> GetCollectionAsync(string href, bool includeArchived)
    {
        var collection = await GetAsync(href);
        return includeArchived
            ? await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction())
            : collection;
    }

    private TalentListItem ToTalentItem(SirenSubEntity entity)
    {
        var talent = SirenProperties.Read<TalentProperties>(entity.Properties);
        return new TalentListItem(
            talent.TalentId,
            talent.Name,
            talent.IsArchived,
            entity.Href ?? throw MissingAction(),
            entity.FindLinkHref(SirenRelations.Skills) ?? throw MissingAction(),
            DisplayName(talent.Name, talent.IsArchived));
    }

    private SkillListItem ToSkillItem(SirenSubEntity entity)
    {
        var skill = SirenProperties.Read<SkillProperties>(entity.Properties);
        return new SkillListItem(
            skill.SkillId,
            skill.Name,
            skill.IsArchived,
            entity.Href ?? throw MissingAction(),
            DisplayName(skill.Name, skill.IsArchived));
    }

    private PrerequisiteCandidate ToCandidate(Guid id, string name, bool isArchived) =>
        new(id, name, isArchived, DisplayName(name, isArchived));

    private string DisplayName(string name, bool isArchived) =>
        isArchived ? $"{name} {Translate("skills.archivedTag")}" : name;

    private void NotifySelectedTalentChanged()
    {
        OnPropertyChanged(nameof(SelectedTalent));
        OnPropertyChanged(nameof(TalentArchiveLabel));
        OnPropertyChanged(nameof(SkillsPlaceholder));
        OnPropertyChanged(nameof(HasSkillsPlaceholder));
        EditTalentCommand.NotifyCanExecuteChanged();
        ToggleTalentArchiveCommand.NotifyCanExecuteChanged();
    }

    private bool CanChangeSelectedTalent() => CanWrite && !IsBusy && SelectedTalent is not null;

    private bool CanChangeSelectedSkill() => CanWrite && !IsBusy && SelectedSkill is not null;

    private protected override void NotifyCommandsChanged()
    {
        NewTalentCommand.NotifyCanExecuteChanged();
        EditTalentCommand.NotifyCanExecuteChanged();
        ToggleTalentArchiveCommand.NotifyCanExecuteChanged();
        NewSkillCommand.NotifyCanExecuteChanged();
        EditSkillCommand.NotifyCanExecuteChanged();
        ToggleSkillArchiveCommand.NotifyCanExecuteChanged();
    }

    private void OnLabelsChanged()
    {
        OnPropertyChanged(nameof(TalentsHeading));
        OnPropertyChanged(nameof(SkillsHeading));
        OnPropertyChanged(nameof(ShowArchivedLabel));
        OnPropertyChanged(nameof(NewLabel));
        OnPropertyChanged(nameof(EditLabel));
        OnPropertyChanged(nameof(TalentArchiveLabel));
        OnPropertyChanged(nameof(SkillArchiveLabel));
        OnPropertyChanged(nameof(TalentsPlaceholder));
        OnPropertyChanged(nameof(SkillsPlaceholder));
    }
}
