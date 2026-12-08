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
            var editor = new CharacterCategoryEditorViewModel(
                Localizer,
                Locale,
                list.Kind.NewTitleKey,
                await LoadBaselineTalentsAsync(list, null),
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
            var editor = new CharacterCategoryEditorViewModel(
                Localizer,
                Locale,
                list.Kind.EditTitleKey,
                await LoadBaselineTalentsAsync(list, entry.BaselineTalentId),
                editor => SubmitCategoryAsync(
                    editor,
                    action,
                    () => version,
                    async () =>
                    {
                        var latest = SirenProperties.Read<CharacterCategoryProperties>((await GetAsync(href)).Properties);
                        version = latest.Version;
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
        var limit = entry.TalentLimit is { } value
            ? string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.limitDetail"), value)
            : Translate("characterCategories.noLimitDetail");
        var baseline = entry.BaselineTalentName is { } name
            ? " · " + string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.baselineDetail"),
                entry.IsBaselineTalentArchived ? $"{name} {Translate("skills.archivedTag")}" : name)
            : string.Empty;
        return new CharacterCategoryListItem(
            entry.EntryId,
            entry.Name,
            entry.IsArchived,
            entity.Href ?? throw MissingAction(),
            entry.IsArchived ? $"{entry.Name} {Translate(list.Kind.ArchivedTagKey)}" : entry.Name,
            limit + baseline);
    }
}
