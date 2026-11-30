using System.Collections.ObjectModel;
using System.Globalization;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.Substances;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// The dialog that manages substance types: create with a role, rename, archive and unarchive. Types are listed by name
/// with their role, which never changes.
/// </summary>
public sealed class SubstanceTypeCatalogViewModel : ScreenViewModel
{
    private readonly ISubstanceDialogService _dialogs;
    private readonly string _href;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _collection;
    private SubstanceTypeListItem? _selectedEntry;
    private bool _showArchived;

    internal SubstanceTypeCatalogViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        ISubstanceDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string href)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _href = href;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        NewCommand = new AsyncCommand(() => RunAsync(CreateAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        RenameCommand = new AsyncCommand(() => RunAsync(RenameAsync), HandleUnexpectedFailure, CanChange);
        ToggleArchivedCommand = new AsyncCommand(() => RunAsync(ToggleArchivedAsync), HandleUnexpectedFailure, CanChange);
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    public AsyncCommand NewCommand { get; }

    public AsyncCommand RenameCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public DelegateCommand CloseCommand { get; }

    public ObservableCollection<SubstanceTypeListItem> Entries { get; } = [];

    /// <summary>Whether anything was changed, so the substance screen reloads its type names.</summary>
    public bool IsChanged { get; private set; }

    public SubstanceTypeListItem? SelectedEntry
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
            OnPropertyChanged(nameof(ToggleArchivedLabel));
            NotifyCommandsChanged();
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
            _reloadCommand.Execute(null);
        }
    }

    public string Title => Translate("substances.substanceTypes");

    public string NewLabel => Translate("substances.newSubstanceType");

    public string RenameLabel => Translate("substances.rename");

    public string CloseLabel => Translate("common.close");

    public string ShowArchivedLabel => Translate("substances.includeArchivedTypes");

    public string ToggleArchivedLabel => Translate(SelectedEntry is { IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string? Placeholder => Entries.Count == 0 ? Translate("common.noResults") : null;

    public bool HasPlaceholder => Placeholder is not null;

    public override Task LoadAsync() => RunAsync(LoadCoreAsync);

    private protected override void OnLocaleChanged() => _reloadCommand.Execute(null);

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[] { NewCommand, RenameCommand, ToggleArchivedCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private async Task LoadCoreAsync()
    {
        var collection = await GetAsync(_href);
        if (ShowArchived)
        {
            collection = await GetAsync(collection.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        }

        _collection = collection;
        IsLoaded = true;
        CanWrite = collection.FindAction("create-substance-type") is not null;
        var selectedId = SelectedEntry?.Id;
        ReplaceAll(Entries, (collection.Entities ?? []).Select(ToListItem));
        SelectedEntry = Entries.FirstOrDefault(entry => entry.Id == selectedId);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
        NotifyCommandsChanged();
    }

    private async Task CreateAsync()
    {
        var collection = _collection ?? throw MissingAction();
        var action = collection.FindAction("create-substance-type") ?? throw MissingAction();
        var roles = SirenProperties.Read<SubstanceTypeCollectionProperties>(collection.Properties).Roles
            .Select(role => new SubstanceOption(role, Translate(SubstanceTexts.RoleKey(role))))
            .ToArray();
        var editor = new SubstanceTypeEditorViewModel(Localizer, Locale, "substances.newSubstanceType", roles,
            editor => SubmitEditorAsync(editor, () => SubmitAsync(action, editor.CreateBody(null)), null));
        await _dialogs.ShowTypeEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved);
    }

    private async Task RenameAsync()
    {
        var saved = await GetAsync(SelectedEntry?.Href ?? throw MissingAction());
        var editor = new SubstanceTypeEditorViewModel(Localizer, Locale, "substances.rename", [],
            editor => SubmitEditorAsync(
                editor,
                async () => saved = await SubmitAsync(
                    saved.FindAction("rename-substance-type") ?? throw MissingAction(),
                    editor.CreateBody(SirenProperties.Read<SubstanceTypeProperties>(saved.Properties).Version)),
                async () =>
                {
                    saved = await GetAsync(saved.FindLinkHref("self") ?? throw MissingAction());
                    editor.Name = SirenProperties.Read<SubstanceTypeProperties>(saved.Properties).Name;
                }));
        editor.Name = SirenProperties.Read<SubstanceTypeProperties>(saved.Properties).Name;
        await _dialogs.ShowTypeEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved);
    }

    private async Task ToggleArchivedAsync()
    {
        var entry = SelectedEntry ?? throw MissingAction();
        var resource = await GetAsync(entry.Href);
        var action = resource.FindAction(entry.IsArchived ? "unarchive-substance-type" : "archive-substance-type")
                     ?? throw MissingAction();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture,
                Translate(entry.IsArchived ? "substances.confirmUnarchiveType" : "substances.confirmArchiveType"), entry.Name),
            Translate(entry.IsArchived ? "skills.unarchive" : "skills.archive"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        await SubmitAsync(action, null);
        await ReloadAfterChangeAsync(true);
    }

    private async Task ReloadAfterChangeAsync(bool isChanged)
    {
        if (!isChanged)
        {
            return;
        }

        IsChanged = true;
        await LoadCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    private SubstanceTypeListItem ToListItem(SirenSubEntity entity)
    {
        var type = SirenProperties.Read<SubstanceTypeProperties>(entity.Properties);
        var name = $"{type.Name} ({Translate(SubstanceTexts.RoleKey(type.Role))})";
        return new SubstanceTypeListItem(type.SubstanceTypeId, type.Name, type.IsArchived, entity.Href ?? throw MissingAction(),
            type.IsArchived ? $"{name} {Translate("substances.archivedTypeTag")}" : name);
    }

    private bool CanChange() => CanWrite && !IsBusy && SelectedEntry is not null;
}
