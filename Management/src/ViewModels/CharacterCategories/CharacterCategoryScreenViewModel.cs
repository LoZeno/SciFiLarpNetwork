using System.Globalization;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.CharacterCategories;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>
/// The species and character types screen: the two lists side by side. It follows only the links and actions the API
/// advertises, so readers see no change commands, and the server still authorizes and validates every change.
/// </summary>
public sealed class CharacterCategoryScreenViewModel : ScreenViewModel, ICharacterCategoryListHost
{
    private readonly ICatalogDialogService _dialogs;
    private readonly string _speciesHref;
    private readonly AsyncCommand _reloadCommand;

    public CharacterCategoryScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        ICatalogDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string speciesHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _speciesHref = speciesHref;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        Species = new CharacterCategoryListViewModel(CharacterCategoryKind.Species, this);
        CharacterTypes = new CharacterCategoryListViewModel(CharacterCategoryKind.CharacterType, this);
    }

    public CharacterCategoryListViewModel Species { get; }

    public CharacterCategoryListViewModel CharacterTypes { get; }

    bool ICharacterCategoryListHost.CanChange => CanWrite && !IsBusy;

    public override Task LoadAsync() => RunAsync(LoadListsAsync);

    string ICharacterCategoryListHost.Translate(string key) => Translate(key);

    void ICharacterCategoryListHost.HandleUnexpectedFailure(Exception exception) => HandleUnexpectedFailure(exception);

    Task ICharacterCategoryListHost.ReloadAsync(CharacterCategoryListViewModel list) =>
        RunAsync(() => LoadListAsync(list, HrefOf(list)));

    Task ICharacterCategoryListHost.CreateAsync(CharacterCategoryListViewModel list) =>
        RunAsync(async () =>
        {
            var action = list.Collection?.FindAction($"create-{list.Kind.ActionSuffix}") ?? throw MissingAction();
            var isSpecies = list == Species;
            var editor = new CharacterCategoryEditorViewModel(
                Localizer,
                Locale,
                list.Kind.NewTitleKey,
                isSpecies,
                isSpecies ? [] : await LoadBaselineTalentsAsync(list, null),
                isSpecies ? await LoadBaselineSkillsAsync(list, []) : [],
                editor => SubmitCategoryAsync(editor, action, () => null, null));
            await _dialogs.ShowCharacterCategoryEditorAsync(editor);
            await ReloadAfterSaveAsync(list, editor);
        });

    Task ICharacterCategoryListHost.EditAsync(CharacterCategoryListViewModel list) =>
        RunAsync(async () =>
        {
            var href = list.SelectedEntry?.Href ?? throw MissingAction();
            var resource = await GetAsync(href);
            var action = resource.FindAction($"update-{list.Kind.ActionSuffix}") ?? throw MissingAction();
            var entry = SirenProperties.Read<CharacterCategoryProperties>(resource.Properties);
            var version = entry.Version;
            var (talents, skills) = await LoadChoicesAsync(list, entry);
            var editor = new CharacterCategoryEditorViewModel(
                Localizer,
                Locale,
                list.Kind.EditTitleKey,
                list == Species,
                talents,
                skills,
                editor => SubmitCategoryAsync(
                    editor,
                    action,
                    () => version,
                    async () =>
                    {
                        var latest = SirenProperties.Read<CharacterCategoryProperties>((await GetAsync(href)).Properties);
                        var (latestTalents, latestSkills) = await LoadChoicesAsync(list, latest);
                        version = latest.Version;
                        editor.ReplaceChoices(latestTalents, latestSkills);
                        Apply(editor, latest);
                    }));
            Apply(editor, entry);
            await _dialogs.ShowCharacterCategoryEditorAsync(editor);
            await ReloadAfterSaveAsync(list, editor);
        });

    Task ICharacterCategoryListHost.ToggleArchiveAsync(CharacterCategoryListViewModel list) =>
        RunAsync(async () =>
        {
            var href = list.SelectedEntry?.Href ?? throw MissingAction();
            var resource = await GetAsync(href);
            var entry = SirenProperties.Read<CharacterCategoryProperties>(resource.Properties);
            var verb = entry.IsArchived ? "unarchive" : "archive";
            var action = resource.FindAction($"{verb}-{list.Kind.ActionSuffix}") ?? throw MissingAction();
            var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
                Translate("skills.confirmTitle"),
                string.Format(CultureInfo.CurrentCulture,
                    Translate(entry.IsArchived ? list.Kind.ConfirmUnarchiveKey : list.Kind.ConfirmArchiveKey), entry.Name),
                Translate($"skills.{verb}"),
                Translate("common.cancel")));
            if (!confirmed)
            {
                return;
            }

            await SubmitAsync(action, null);
            await LoadListAsync(list, HrefOf(list));
            StatusMessage = Translate("actions.completed");
        });

    private protected override void OnLocaleChanged()
    {
        Species.NotifyLabelsChanged();
        CharacterTypes.NotifyLabelsChanged();
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        Species.NotifyCommandsChanged();
        CharacterTypes.NotifyCommandsChanged();
    }

    private async Task LoadListsAsync()
    {
        var species = await LoadListAsync(Species, _speciesHref);
        await LoadListAsync(CharacterTypes, species.FindLinkHref(SirenRelations.CharacterTypes) ?? throw MissingAction());
        CanWrite = species.FindAction($"create-{CharacterCategoryKind.Species.ActionSuffix}") is not null;
        IsLoaded = true;
    }

    private async Task<SirenEntity> LoadListAsync(CharacterCategoryListViewModel list, string href)
    {
        var collection = await GetAsync(href);
        if (list.ShowArchived)
        {
            collection = await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        }

        list.Show(collection, (collection.Entities ?? []).Select(entity => ToItem(list, entity)).ToArray());
        return collection;
    }

    private string HrefOf(CharacterCategoryListViewModel list) =>
        list == Species
            ? _speciesHref
            : Species.Collection?.FindLinkHref(SirenRelations.CharacterTypes) ?? throw MissingAction();

    /// <summary>The baseline talents a character type may give, or the baseline skills a species may give.</summary>
    private async Task<(BaselineTalentChoice[] Talents, BaselineSkillChoice[] Skills)> LoadChoicesAsync(
        CharacterCategoryListViewModel list,
        CharacterCategoryProperties entry) =>
        list == Species
            ? ([], await LoadBaselineSkillsAsync(list, [.. (entry.BaselineSkills ?? []).Select(skill => skill.SkillId)]))
            : (await LoadBaselineTalentsAsync(list, entry.BaselineTalentId), []);

    /// <summary>Talents not archived, plus the entry's current baseline talent when it is archived.</summary>
    private async Task<BaselineTalentChoice[]> LoadBaselineTalentsAsync(CharacterCategoryListViewModel list, Guid? currentTalentId)
    {
        var talents = await GetAsync(list.Collection?.FindLinkHref(SirenRelations.Talents) ?? throw MissingAction());
        var withArchived = await GetAsync(talents.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        return (withArchived.Entities ?? [])
            .Select(entity => SirenProperties.Read<TalentProperties>(entity.Properties))
            .Where(talent => !talent.IsArchived || talent.TalentId == currentTalentId)
            .Select(talent => new BaselineTalentChoice(
                talent.TalentId,
                talent.Name,
                talent.IsArchived,
                talent.IsArchived ? $"{talent.Name} {Translate("skills.archivedTag")}" : talent.Name))
            .ToArray();
    }

    /// <summary>Skills not archived, plus the species' current baseline skills when they are archived.</summary>
    private async Task<BaselineSkillChoice[]> LoadBaselineSkillsAsync(CharacterCategoryListViewModel list, IReadOnlyList<Guid> currentSkillIds)
    {
        var skills = await GetAsync(list.Collection?.FindLinkHref(SirenRelations.Skills) ?? throw MissingAction());
        var withArchived = await GetAsync(skills.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        return (withArchived.Entities ?? [])
            .Select(entity => SirenProperties.Read<SkillProperties>(entity.Properties))
            .Where(skill => !skill.IsArchived || currentSkillIds.Contains(skill.SkillId))
            .OrderBy(skill => skill.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(skill => new BaselineSkillChoice(
                skill.SkillId,
                skill.Name,
                skill.IsMultiPurchase,
                skill.IsArchived,
                skill.IsArchived ? $"{skill.Name} {Translate("skills.archivedTag")}" : skill.Name))
            .ToArray();
    }

    private Task<bool> SubmitCategoryAsync(
        CharacterCategoryEditorViewModel editor,
        SirenAction action,
        Func<long?> version,
        Func<Task>? reloadAfterConflict) =>
        editor.TryCreateRequestBody(version(), out var body)
            ? SubmitEditorAsync(editor, () => SubmitAsync(action, body), reloadAfterConflict)
            : Task.FromResult(false);

    private static void Apply(CharacterCategoryEditorViewModel editor, CharacterCategoryProperties entry)
    {
        editor.Name = entry.Name;
        editor.TalentLimit = entry.TalentLimit;
        editor.SelectBaselineTalent(entry.BaselineTalentId);
        editor.ShowBaselineSkills((entry.BaselineSkills ?? []).Select(skill => (skill.SkillId, skill.Count)));
    }

    private async Task ReloadAfterSaveAsync(CharacterCategoryListViewModel list, CatalogEditorViewModel editor)
    {
        if (!editor.IsSaved)
        {
            return;
        }

        await LoadListAsync(list, HrefOf(list));
        StatusMessage = Translate("actions.completed");
    }

    private CharacterCategoryListItem ToItem(CharacterCategoryListViewModel list, SirenSubEntity entity)
    {
        var entry = SirenProperties.Read<CharacterCategoryProperties>(entity.Properties);
        return new CharacterCategoryListItem(
            entry.EntryId,
            entry.Name,
            entry.IsArchived,
            entity.Href ?? throw MissingAction(),
            entry.IsArchived ? $"{entry.Name} {Translate(list.Kind.ArchivedTagKey)}" : entry.Name,
            list == Species ? SpeciesDetail(entry) : CharacterTypeDetail(entry));
    }

    /// <summary>"Baseline skills: Logic, Nerve pinch ×2", or "No baseline skills".</summary>
    private string SpeciesDetail(CharacterCategoryProperties entry) =>
        entry.BaselineSkills is { Count: > 0 } skills
            ? string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.baselineSkillsDetail"),
                string.Join(", ", skills.Select(skill =>
                {
                    var name = skill.Count > 1
                        ? string.Format(CultureInfo.CurrentCulture, Translate("characterSkills.baselineSkillCount"), skill.Name, skill.Count)
                        : skill.Name;
                    return skill.IsArchived ? $"{name} {Translate("skills.archivedTag")}" : name;
                })))
            : Translate("characterCategories.noBaselineSkillsDetail");

    /// <summary>"Talent limit: 3 · Baseline talent: Empath", or "No talent limit".</summary>
    private string CharacterTypeDetail(CharacterCategoryProperties entry)
    {
        var limit = entry.TalentLimit is { } value
            ? string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.limitDetail"), value)
            : Translate("characterCategories.noLimitDetail");
        var baseline = entry.BaselineTalentName is { } name
            ? " · " + string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.baselineDetail"),
                entry.IsBaselineTalentArchived ? $"{name} {Translate("skills.archivedTag")}" : name)
            : string.Empty;
        return limit + baseline;
    }
}
