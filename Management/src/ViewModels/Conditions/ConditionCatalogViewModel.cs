using System.Collections.ObjectModel;
using System.Globalization;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Conditions;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>
/// The dialog that manages the condition catalog: create, edit, archive and unarchive. It follows only the actions the
/// API advertises, so readers can browse the catalog but see no change commands.
/// </summary>
public sealed class ConditionCatalogViewModel : ScreenViewModel
{
    private const string SampleCodeAlreadyUsedCode = "errors.sampleCodeAlreadyUsed";

    /// <summary>The error detail with the sample code that is already used.</summary>
    private const string SampleCodeKey = "sampleCode";

    /// <summary>The error detail naming the condition that already has a sample code.</summary>
    private const string SampleCodeHolderKey = "sampleCodeHolder";

    private readonly IConditionDialogService _dialogs;
    private readonly string _href;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _collection;
    private ConditionListItem? _selectedEntry;
    private bool _showArchived;

    internal ConditionCatalogViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IConditionDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string href)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _href = href;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        NewCommand = new AsyncCommand(() => RunAsync(CreateAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        EditCommand = new AsyncCommand(() => RunAsync(EditAsync), HandleUnexpectedFailure, CanChange);
        ToggleArchivedCommand = new AsyncCommand(() => RunAsync(ToggleArchivedAsync), HandleUnexpectedFailure, CanChange);
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public DelegateCommand CloseCommand { get; }

    public ObservableCollection<ConditionListItem> Entries { get; } = [];

    /// <summary>Whether anything was changed, so the condition screen reloads the names it shows.</summary>
    public bool IsChanged { get; private set; }

    public ConditionListItem? SelectedEntry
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
            OnPropertyChanged(nameof(SelectedDescription));
            OnPropertyChanged(nameof(SelectedSampleCodes));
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

    public string Title => Translate("conditions.catalog");

    public string NewLabel => Translate("conditions.newCondition");

    public string EditLabel => Translate("skills.edit");

    public string CloseLabel => Translate("common.close");

    public string ShowArchivedLabel => Translate("skills.showArchived");

    public string DescriptionLabel => Translate("conditions.description");

    public string SampleCodesLabel => Translate("conditions.sampleCodes");

    public string ToggleArchivedLabel => Translate(SelectedEntry is { IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string SelectedDescription => SelectedEntry?.Description ?? string.Empty;

    public string SelectedSampleCodes => string.Join(", ", SelectedEntry?.SampleCodes ?? []);

    public string? Placeholder => Entries.Count == 0 ? Translate("common.noResults") : null;

    public bool HasPlaceholder => Placeholder is not null;

    public override Task LoadAsync() => RunAsync(LoadCoreAsync);

    private protected override string Describe(ManagementApiException failure) =>
        failure.ErrorCode == SampleCodeAlreadyUsedCode
        && failure.Errors.TryGetValue(SampleCodeHolderKey, out var names)
        && failure.Errors.TryGetValue(SampleCodeKey, out var codes)
            ? string.Format(CultureInfo.CurrentCulture, base.Describe(failure), string.Join(", ", names), string.Join(", ", codes))
            : base.Describe(failure);

    private protected override void OnLocaleChanged() => _reloadCommand.Execute(null);

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[] { NewCommand, EditCommand, ToggleArchivedCommand })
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
        CanWrite = collection.FindAction("create-condition") is not null;
        var selectedId = SelectedEntry?.ConditionId;
        ReplaceAll(Entries, (collection.Entities ?? []).Select(ToListItem));
        SelectedEntry = Entries.FirstOrDefault(entry => entry.ConditionId == selectedId);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
        NotifyCommandsChanged();
    }

    private async Task CreateAsync()
    {
        var action = _collection?.FindAction("create-condition") ?? throw MissingAction();
        var editor = new ConditionEditorViewModel(Localizer, Locale, "conditions.newCondition",
            editor => SubmitEditorAsync(editor, () => SubmitAsync(action, editor.CreateRequestBody(null)), null));
        await _dialogs.ShowEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved);
    }

    private async Task EditAsync()
    {
        var href = SelectedEntry?.Href ?? throw MissingAction();
        var resource = await GetAsync(href);
        var action = resource.FindAction("update-condition") ?? throw MissingAction();
        var condition = SirenProperties.Read<ConditionProperties>(resource.Properties);
        var version = condition.Version;
        var editor = new ConditionEditorViewModel(Localizer, Locale, "conditions.editCondition",
            editor => SubmitEditorAsync(
                editor,
                () => SubmitAsync(action, editor.CreateRequestBody(version)),
                async () =>
                {
                    var latest = SirenProperties.Read<ConditionProperties>((await GetAsync(href)).Properties);
                    version = latest.Version;
                    Apply(editor, latest);
                }));
        Apply(editor, condition);
        await _dialogs.ShowEditorAsync(editor);
        await ReloadAfterChangeAsync(editor.IsSaved);
    }

    private async Task ToggleArchivedAsync()
    {
        var entry = SelectedEntry ?? throw MissingAction();
        var resource = await GetAsync(entry.Href);
        var action = resource.FindAction(entry.IsArchived ? "unarchive-condition" : "archive-condition")
                     ?? throw MissingAction();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture,
                Translate(entry.IsArchived ? "conditions.confirmUnarchive" : "conditions.confirmArchive"), entry.Name),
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

    private static void Apply(ConditionEditorViewModel editor, ConditionProperties condition)
    {
        editor.Name = condition.Name;
        editor.Description = condition.Description;
        editor.ShowSampleCodes(condition.SampleCodes);
    }

    private ConditionListItem ToListItem(SirenSubEntity entity)
    {
        var condition = SirenProperties.Read<ConditionProperties>(entity.Properties);
        return new ConditionListItem(
            condition.ConditionId,
            condition.Name,
            condition.Description,
            condition.IsArchived,
            entity.Href ?? throw MissingAction(),
            condition.IsArchived ? $"{condition.Name} {Translate("conditions.archivedTag")}" : condition.Name)
        {
            SampleCodes = condition.SampleCodes
        };
    }

    private bool CanChange() => CanWrite && !IsBusy && SelectedEntry is not null;
}
