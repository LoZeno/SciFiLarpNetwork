using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Items;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.Substances;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Items;

namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// The substances screen: a paged substance list filtered by type and searched by text, the selected substance's
/// details, recipe and printed copies, and printing. Changing the filter, the search or the archive switch starts again
/// from the first page; a slower answer for an earlier list never replaces a newer one. Every change happens in a modal
/// dialog, so moving through the list never discards typed input.
/// </summary>
public sealed class SubstanceScreenViewModel : ScreenViewModel
{
    private const string PdfMediaType = "application/pdf";
    private const string IngredientCardsFileName = "ingredient-cards.pdf";
    private const string SubstanceCardsFileName = "substance-cards.pdf";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ISubstanceDialogService _dialogs;
    private readonly string _substancesHref;
    private readonly AsyncCommand _reloadSubstancesCommand;
    private readonly AsyncCommand _reloadDetailsCommand;
    private SirenEntity? _collection;
    private SirenEntity? _substance;
    private Dictionary<Guid, SubstanceTypeProperties> _types = [];
    private Dictionary<Guid, ItemCatalogEntryProperties> _rarities = [];
    private SubstanceListItem? _selectedSubstance;
    private SubstanceChoice? _selectedTypeFilter;
    private SubstanceIngredientListItem? _selectedIngredient;
    private ItemCopyListItem? _selectedCopy;
    private ItemPrintListItem? _selectedPrint;
    private ItemCopyListItem[] _allCopies = [];
    private Guid? _printToSelect;
    private string _search = string.Empty;
    private string _copiesPerSubstanceText = "1";
    private bool _showArchived;
    private bool _isApplyingFilters;
    private int _listGeneration;
    private int _detailsGeneration;
    private SubstanceProperties? _details;
    private byte[]? _detailImage;
    private (Guid PrintId, Guid[] SubstanceIds, int Copies)? _unansweredPrint;

    public SubstanceScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        ISubstanceDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string substancesHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _substancesHref = substancesHref;
        _reloadSubstancesCommand = new AsyncCommand(() => RunAsync(() => LoadSubstancesCoreAsync(null)), HandleUnexpectedFailure);
        _reloadDetailsCommand = new AsyncCommand(() => RunAsync(LoadDetailsCoreAsync), HandleUnexpectedFailure);
        SearchCommand = new AsyncCommand(() => RunAsync(() => LoadSubstancesCoreAsync(null)), HandleUnexpectedFailure, () => !IsBusy);
        PreviousCommand = new AsyncCommand(
            () => RunAsync(() => LoadSubstancesCoreAsync(_collection?.FindLinkHref(SirenRelations.Previous))),
            HandleUnexpectedFailure,
            () => !IsBusy && _collection?.FindLinkHref(SirenRelations.Previous) is not null);
        NextCommand = new AsyncCommand(
            () => RunAsync(() => LoadSubstancesCoreAsync(_collection?.FindLinkHref(SirenRelations.Next))),
            HandleUnexpectedFailure,
            () => !IsBusy && _collection?.FindLinkHref(SirenRelations.Next) is not null);
        NewCommand = new AsyncCommand(() => RunAsync(CreateSubstanceAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        EditCommand = new AsyncCommand(() => RunAsync(EditSubstanceAsync), HandleUnexpectedFailure, CanChangeSubstance);
        CloneCommand = new AsyncCommand(() => RunAsync(CloneSubstanceAsync), HandleUnexpectedFailure, CanChangeSubstance);
        ToggleArchivedCommand = new AsyncCommand(() => RunAsync(ToggleArchivedAsync), HandleUnexpectedFailure, CanChangeSubstance);
        AddIngredientCommand = new AsyncCommand(() => RunAsync(AddIngredientAsync), HandleUnexpectedFailure, CanChangeRecipe);
        ChangeQuantityCommand = new AsyncCommand(() => RunAsync(ChangeQuantityAsync), HandleUnexpectedFailure, CanChangeIngredient);
        RemoveIngredientCommand = new AsyncCommand(() => RunAsync(RemoveIngredientAsync), HandleUnexpectedFailure, CanChangeIngredient);
        PreviewCommand = new AsyncCommand(() => RunAsync(PreviewAsync), HandleUnexpectedFailure,
            () => CanPrint("preview-substance-cards"));
        PrintCommand = new AsyncCommand(() => RunAsync(PrintAsync), HandleUnexpectedFailure, () => CanPrint("print-substance-cards"));
        ReprintCommand = new AsyncCommand(() => RunAsync(() => ReprintAsync(SelectedCopyIds())), HandleUnexpectedFailure,
            () => !IsBusy && SelectedCopies.Count > 0 && _collection?.FindAction("reprint-substance-cards") is not null);
        ReprintPrintCommand = new AsyncCommand(() => RunAsync(ReprintSelectedPrintAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedPrint is not null && _collection?.FindAction("reprint-substance-print") is not null);
        ToggleCopyActiveCommand = new AsyncCommand(() => RunAsync(ToggleCopyActiveAsync), HandleUnexpectedFailure,
            () => CanWrite && !IsBusy && SelectedCopy is not null && SelectedCopies.Count <= 1);
        ManageTypesCommand = new AsyncCommand(() => RunAsync(ManageTypesAsync), HandleUnexpectedFailure,
            () => !IsBusy && _collection is not null);
        SelectedSubstances.CollectionChanged += (_, _) => NotifyCommandsChanged();
        SelectedCopies.CollectionChanged += (_, _) => NotifyCommandsChanged();
    }

    public AsyncCommand SearchCommand { get; }

    public AsyncCommand PreviousCommand { get; }

    public AsyncCommand NextCommand { get; }

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    public AsyncCommand CloneCommand { get; }

    public AsyncCommand ToggleArchivedCommand { get; }

    public AsyncCommand AddIngredientCommand { get; }

    public AsyncCommand ChangeQuantityCommand { get; }

    public AsyncCommand RemoveIngredientCommand { get; }

    public AsyncCommand PreviewCommand { get; }

    public AsyncCommand PrintCommand { get; }

    public AsyncCommand ReprintCommand { get; }

    /// <summary>Reprints every copy of the selected print.</summary>
    public AsyncCommand ReprintPrintCommand { get; }

    public AsyncCommand ToggleCopyActiveCommand { get; }

    public AsyncCommand ManageTypesCommand { get; }

    public ObservableCollection<SubstanceListItem> Substances { get; } = [];

    /// <summary>The substances whose cards are printed, kept in step with the list's selection.</summary>
    public ObservableCollection<SubstanceListItem> SelectedSubstances { get; } = [];

    public ObservableCollection<SubstanceChoice> TypeFilters { get; } = [];

    public ObservableCollection<SubstanceIngredientListItem> Ingredients { get; } = [];

    /// <summary>The substance's prints, newest first.</summary>
    public ObservableCollection<ItemPrintListItem> Prints { get; } = [];

    /// <summary>The copies of the selected print.</summary>
    public ObservableCollection<ItemCopyListItem> Copies { get; } = [];

    /// <summary>The copies to reprint, kept in step with the copy list's selection.</summary>
    public ObservableCollection<ItemCopyListItem> SelectedCopies { get; } = [];

    public SubstanceListItem? SelectedSubstance
    {
        get => _selectedSubstance;
        set
        {
            if (_selectedSubstance == value)
            {
                return;
            }

            var changed = _selectedSubstance?.SubstanceId != value?.SubstanceId;
            _selectedSubstance = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleArchivedLabel));
            NotifyCommandsChanged();
            if (changed)
            {
                _reloadDetailsCommand.Execute(null);
            }
        }
    }

    public SubstanceChoice? SelectedTypeFilter
    {
        get => _selectedTypeFilter;
        set
        {
            if (_selectedTypeFilter == value)
            {
                return;
            }

            _selectedTypeFilter = value;
            OnPropertyChanged();
            if (!_isApplyingFilters)
            {
                _reloadSubstancesCommand.Execute(null);
            }
        }
    }

    public SubstanceIngredientListItem? SelectedIngredient
    {
        get => _selectedIngredient;
        set
        {
            if (_selectedIngredient == value)
            {
                return;
            }

            _selectedIngredient = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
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

    public string CopiesPerSubstanceText
    {
        get => _copiesPerSubstanceText;
        set
        {
            if (_copiesPerSubstanceText == value)
            {
                return;
            }

            _copiesPerSubstanceText = value;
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
            _reloadSubstancesCommand.Execute(null);
        }
    }

    public bool HasDetails => _details is not null;

    /// <summary>Whether the selected substance has a recipe: every role but ingredient.</summary>
    public bool HasRecipe => _details is { HasRecipe: true };

    public string DetailName => _details?.Name ?? string.Empty;

    public string DetailType => _details is { } substance ? TypeName(substance.SubstanceTypeId) : string.Empty;

    public string DetailRole => _details is { } substance ? Translate(SubstanceTexts.RoleKey(substance.Role)) : string.Empty;

    public string DetailRarity => _details is { } substance ? RarityName(substance.RarityId) : string.Empty;

    public string DetailUseMode => _details is { } substance ? Translate(SubstanceTexts.UseModeKey(substance.UseMode)) : string.Empty;

    public string DetailEfficacy => _details?.Efficacy.ToString(CultureInfo.CurrentCulture) ?? string.Empty;

    /// <summary>Whether the selected substance can be made at a workbench, so its recipe level means something.</summary>
    public bool HasRecipeLevel => _details is { Ingredients.Count: > 0 };

    public string DetailRecipeLevel => _details?.RecipeLevel.ToString(CultureInfo.CurrentCulture) ?? string.Empty;

    public string DetailCost => _details?.Cost.ToString(CultureInfo.CurrentCulture) ?? string.Empty;

    public string DetailExpires =>
        _details?.ExpiresOn?.ToString("d", CultureInfo.CurrentCulture) ?? Translate("substances.notSet");

    public string DetailDescription => _details?.Description ?? string.Empty;

    public string DetailEffect => _details?.Effect ?? string.Empty;

    public byte[]? DetailImage => _detailImage;

    public bool HasDetailImage => _detailImage is not null;

    public string SubstancesHeading => Translate("substances.substances");

    public string DetailsHeading => Translate("substances.details");

    public string RecipeHeading => Translate("substances.recipe");

    public string CopiesHeading => Translate("substances.copies");

    public string SearchLabel => Translate("substances.search");

    public string TypeFilterLabel => Translate("substances.type");

    public string ShowArchivedLabel => Translate("substances.includeArchived");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string NewLabel => Translate("substances.new");

    public string EditLabel => Translate("skills.edit");

    public string CloneLabel => Translate("substances.clone");

    public string ToggleArchivedLabel => Translate(SelectedSubstance is { IsArchived: true } ? "skills.unarchive" : "skills.archive");

    public string AddIngredientLabel => Translate("substances.addIngredient");

    public string ChangeQuantityLabel => Translate("substances.changeQuantity");

    public string RemoveIngredientLabel => Translate("substances.removeIngredient");

    public string CopiesPerSubstanceLabel => Translate("substances.copiesPerSubstance");

    public string PreviewLabel => Translate("substances.previewCards");

    public string PrintLabel => Translate("substances.printCards");

    public string ReprintLabel => Translate("substances.reprint");

    public string ReprintPrintLabel => Translate("substances.reprintPrint");

    public string PrintsHeading => Translate("substances.prints");

    public string ToggleCopyActiveLabel =>
        Translate(SelectedCopy is { IsActive: false } ? "substances.reactivateCopy" : "substances.deactivateCopy");

    public string ManageTypesLabel => Translate("substances.substanceTypes");

    public string RoleLabel => Translate("substances.role");

    public string RarityLabel => Translate("substances.rarity");

    public string UseModeLabel => Translate("substances.useMode");

    public string EfficacyLabel => Translate("substances.efficacy");

    public string RecipeLevelLabel => Translate("substances.recipeLevel");

    public string CostLabel => Translate("substances.cost");

    public string ExpiresOnLabel => Translate("substances.expiresOn");

    public string DescriptionLabel => Translate("substances.description");

    public string EffectLabel => Translate("substances.effect");

    public string NoRecipeText => Translate("substances.noRecipe");

    public string PageText { get; private set; } = string.Empty;

    public string? SubstancesPlaceholder => Substances.Count == 0 ? Translate("common.noResults") : null;

    public bool HasSubstancesPlaceholder => SubstancesPlaceholder is not null;

    public string? DetailsPlaceholder => HasDetails ? null : Translate("substances.selectSubstance");

    public bool HasDetailsPlaceholder => DetailsPlaceholder is not null;

    public override Task LoadAsync() => RunAsync(() => LoadSubstancesCoreAsync(null));

    private protected override void OnLocaleChanged()
    {
        foreach (var property in typeof(SubstanceScreenViewModel).GetProperties().Where(property =>
                     property.Name.EndsWith("Label", StringComparison.Ordinal)
                     || property.Name.EndsWith("Heading", StringComparison.Ordinal)
                     || property.Name.EndsWith("Text", StringComparison.Ordinal)))
        {
            OnPropertyChanged(property.Name);
        }

        _reloadSubstancesCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     SearchCommand, PreviousCommand, NextCommand, NewCommand, EditCommand, CloneCommand, ToggleArchivedCommand,
                     AddIngredientCommand, ChangeQuantityCommand, RemoveIngredientCommand, PreviewCommand, PrintCommand,
                     ReprintCommand, ReprintPrintCommand, ToggleCopyActiveCommand, ManageTypesCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Loads <paramref name="href"/>, or the first page matching the current type, search text and archive switch.</summary>
    private async Task LoadSubstancesCoreAsync(string? href)
    {
        var generation = ++_listGeneration;
        var collection = await GetAsync(href ?? _substancesHref);
        if (href is null && (!string.IsNullOrWhiteSpace(Search) || ShowArchived || SelectedTypeFilter?.Id is not null))
        {
            var search = collection.FindAction("search-substances") ?? throw MissingAction();
            collection = await GetAsync(search.ToQueryHref(new Dictionary<string, string?>
            {
                ["search"] = Search,
                ["substanceTypeId"] = SelectedTypeFilter?.Id?.ToString("D"),
                ["includeArchived"] = ShowArchived ? "true" : null
            }));
        }

        var types = (await CatalogAsync(collection, SirenRelations.SubstanceTypes))
            .Select(entity => SirenProperties.Read<SubstanceTypeProperties>(entity.Properties))
            .ToDictionary(type => type.SubstanceTypeId);
        var rarities = (await CatalogAsync(collection, SirenRelations.Rarities))
            .Select(entity => SirenProperties.Read<ItemCatalogEntryProperties>(entity.Properties))
            .ToDictionary(rarity => rarity.Id);
        if (generation != _listGeneration)
        {
            return;
        }

        _collection = collection;
        _types = types;
        _rarities = rarities;
        IsLoaded = true;
        CanWrite = collection.FindAction("create-substance") is not null;
        ApplyTypeFilters();
        var page = SirenProperties.Read<SubstanceCollectionProperties>(collection.Properties);
        PageText = string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);
        OnPropertyChanged(nameof(PageText));
        var selectedId = SelectedSubstance?.SubstanceId;
        ReplaceAll(Substances, (collection.Entities ?? []).Select(ToListItem));
        SelectedSubstance = Substances.FirstOrDefault(substance => substance.SubstanceId == selectedId);
        KeepOnlySelectedSubstanceForPrinting();
        OnPropertyChanged(nameof(SubstancesPlaceholder));
        OnPropertyChanged(nameof(HasSubstancesPlaceholder));
        NotifyCommandsChanged();
        await LoadDetailsCoreAsync();
    }

    /// <summary>Every entry of a linked catalog, archived ones included, so archived names still show.</summary>
    private async Task<IReadOnlyList<SirenSubEntity>> CatalogAsync(SirenEntity collection, string rel)
    {
        var catalog = await GetAsync(collection.FindLinkHref(rel) ?? throw MissingAction());
        catalog = await GetAsync(catalog.FindLinkHref(SirenRelations.WithArchived) ?? throw MissingAction());
        return catalog.Entities ?? [];
    }

    private void ApplyTypeFilters()
    {
        var selectedId = SelectedTypeFilter?.Id;
        _isApplyingFilters = true;
        try
        {
            ReplaceAll(TypeFilters,
            [
                new SubstanceChoice(null, Translate("substances.allTypes")),
                .. TypeChoices(selectedId, role: null)
            ]);
            SelectedTypeFilter = TypeFilters.FirstOrDefault(choice => choice.Id == selectedId) ?? TypeFilters[0];
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    /// <summary>
    /// Types that are not archived, plus <paramref name="currentId"/> when it was archived since, as “Name (Role)”;
    /// only those of <paramref name="role"/> when it is set.
    /// </summary>
    private SubstanceChoice[] TypeChoices(Guid? currentId, string? role) =>
    [
        .. _types.Values
            .Where(type => (!type.IsArchived || type.SubstanceTypeId == currentId) && (role is null || type.Role == role))
            .OrderBy(type => type.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(type => new SubstanceChoice(type.SubstanceTypeId, $"{type.Name} ({Translate(SubstanceTexts.RoleKey(type.Role))})",
                type.Role))
    ];

    /// <summary>Rarities that are not archived, plus <paramref name="currentId"/> when it was archived since, in order.</summary>
    private SubstanceChoice[] RarityChoices(Guid? currentId) =>
    [
        .. _rarities.Values
            .Where(rarity => !rarity.IsArchived || rarity.Id == currentId)
            .OrderBy(rarity => rarity.Position)
            .Select(rarity => new SubstanceChoice(rarity.Id, rarity.Name))
    ];

    private SubstanceOption[] UseModeChoices() =>
    [
        .. SirenProperties.Read<SubstanceCollectionProperties>((_collection ?? throw MissingAction()).Properties).UseModes
            .Select(useMode => new SubstanceOption(useMode, Translate(SubstanceTexts.UseModeKey(useMode))))
    ];

    /// <summary>Loads the selected substance, its picture and its copies; clears them when nothing is selected.</summary>
    private async Task LoadDetailsCoreAsync()
    {
        var generation = ++_detailsGeneration;
        SirenEntity? substance = null;
        SirenEntity? copies = null;
        byte[]? image = null;
        if (SelectedSubstance is { } selected)
        {
            substance = await GetAsync(selected.Href);
            copies = await GetAsync(substance.FindLinkHref(SirenRelations.SubstanceCopies) ?? throw MissingAction());
            image = await TryGetImageAsync(substance);
        }

        if (generation != _detailsGeneration)
        {
            return;
        }

        _substance = substance;
        _details = substance is null ? null : SirenProperties.Read<SubstanceProperties>(substance.Properties);
        _detailImage = image;
        ReplaceAll(Ingredients, (_details?.Ingredients ?? []).Select(ToIngredientItem));
        SelectedIngredient = null;
        ShowPrints(copies);

        foreach (var name in new[]
                 {
                     nameof(HasDetails), nameof(HasRecipe), nameof(DetailName), nameof(DetailType), nameof(DetailRole),
                     nameof(DetailRarity), nameof(DetailUseMode), nameof(DetailEfficacy), nameof(DetailCost),
                     nameof(HasRecipeLevel), nameof(DetailRecipeLevel),
                     nameof(DetailExpires), nameof(DetailDescription), nameof(DetailEffect), nameof(DetailImage),
                     nameof(HasDetailImage), nameof(DetailsPlaceholder), nameof(HasDetailsPlaceholder)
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
        var properties = (copies?.Entities ?? []).Select(entity => SirenProperties.Read<SubstanceCopyProperties>(entity.Properties))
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

    /// <summary>A picture that cannot be downloaded is not shown; the rest of the substance still is.</summary>
    private async Task<byte[]?> TryGetImageAsync(SirenEntity substance)
    {
        if (substance.FindLinkHref(SirenRelations.SubstanceImage) is not { } href)
        {
            return null;
        }

        try
        {
            return await ApiClient.GetImageAsync(ApiBaseUrl, href, Locale);
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            return null;
        }
    }

    private async Task CreateSubstanceAsync()
    {
        var action = (_collection ?? throw MissingAction()).FindAction("create-substance") ?? throw MissingAction();
        SirenEntity? saved = null;
        var editor = NewEditor("substances.newSubstance", isClone: false, TypeChoices(null, role: null), null,
            editor => SubmitEditorAsync(editor, () => CreateAsync(action, editor, null, () => saved, value => saved = value), null));
        editor.EditRecipe([], text => SearchIngredientsAsync(text, null), _dialogs.ShowIngredientEditorAsync);
        await _dialogs.ShowSubstanceEditorAsync(editor);
        await ReloadAfterSaveAsync(editor.IsSaved, saved);
    }

    private async Task EditSubstanceAsync()
    {
        var saved = await GetAsync(SelectedSubstance?.Href ?? throw MissingAction());
        var substance = SirenProperties.Read<SubstanceProperties>(saved.Properties);
        var editor = NewEditor("substances.editSubstance", isClone: false,
            TypeChoices(substance.SubstanceTypeId, substance.Role), substance.RarityId,
            editor => SubmitEditorAsync(
                editor,
                async () =>
                {
                    saved = await UpdateDetailsAsync(saved, editor);
                    saved = await SaveImageChangeAsync(saved, editor);
                },
                async () =>
                {
                    saved = await GetAsync(saved.FindLinkHref("self") ?? throw MissingAction());
                    editor.Apply(SirenProperties.Read<SubstanceProperties>(saved.Properties));
                }));
        editor.Apply(substance);
        editor.ShowSavedImage(await TryGetImageAsync(saved));
        await _dialogs.ShowSubstanceEditorAsync(editor);
        await ReloadAfterSaveAsync(editor.IsSaved, saved);
    }

    /// <summary>
    /// Opens the dialog filled with the substance's fields and recipe; saving creates a new substance with the recipe as
    /// changed in the dialog and, unless the picture is changed, the same picture. A type or rarity archived since is
    /// left unselected, because the server refuses to create a substance with it.
    /// </summary>
    private async Task CloneSubstanceAsync()
    {
        var action = (_collection ?? throw MissingAction()).FindAction("create-substance") ?? throw MissingAction();
        var sourceResource = await GetAsync(SelectedSubstance?.Href ?? throw MissingAction());
        var source = SirenProperties.Read<SubstanceProperties>(sourceResource.Properties);
        SirenEntity? saved = null;
        var editor = NewEditor("substances.cloneSubstance", isClone: true, TypeChoices(null, role: null), null,
            editor => SubmitEditorAsync(editor,
                () => CreateAsync(action, editor, source.SubstanceId, () => saved, value => saved = value), null));
        editor.Apply(source);
        editor.EditRecipe(source.Ingredients, text => SearchIngredientsAsync(text, null), _dialogs.ShowIngredientEditorAsync);
        editor.ShowSavedImage(await TryGetImageAsync(sourceResource));
        await _dialogs.ShowSubstanceEditorAsync(editor);
        await ReloadAfterSaveAsync(editor.IsSaved, saved);
    }

    /// <summary>
    /// The first save creates the substance with its recipe; a later save, after a failed picture upload, only changes
    /// its details and picture.
    /// </summary>
    private async Task CreateAsync(SirenAction action, SubstanceEditorViewModel editor, Guid? clonedFromSubstanceId,
        Func<SirenEntity?> saved, Action<SirenEntity> setSaved)
    {
        if (saved() is not { } existing)
        {
            setSaved(await SubmitAsync(action, editor.CreateBody(null, editor.IngredientsToSave(), clonedFromSubstanceId)));
            editor.MarkCreated();
        }
        else
        {
            setSaved(await UpdateDetailsAsync(existing, editor));
        }

        setSaved(await SaveImageChangeAsync(saved()!, editor));
    }

    private SubstanceEditorViewModel NewEditor(string titleKey, bool isClone, IReadOnlyList<SubstanceChoice> types,
        Guid? rarityId, Func<SubstanceEditorViewModel, Task<bool>> submit)
    {
        var limits = SirenProperties.Read<SubstanceCollectionProperties>((_collection ?? throw MissingAction()).Properties);
        return new SubstanceEditorViewModel(
            Localizer,
            Locale,
            titleKey,
            types,
            RarityChoices(rarityId),
            UseModeChoices(),
            isClone,
            new SubstanceRecipeLimits(limits.MaximumQuantity, limits.MaximumIngredients),
            limits.MaximumImageByteCount,
            _dialogs.PickImageAsync,
            submit);
    }

    private Task<SirenEntity> UpdateDetailsAsync(SirenEntity saved, SubstanceEditorViewModel editor) =>
        SubmitAsync(
            saved.FindAction("update-substance") ?? throw MissingAction(),
            editor.CreateBody(SirenProperties.Read<SubstanceProperties>(saved.Properties).Version, null, null));

    /// <summary>Sends the picture change the dialog holds, using the actions and version of the substance just saved.</summary>
    private async Task<SirenEntity> SaveImageChangeAsync(SirenEntity saved, SubstanceEditorViewModel editor)
    {
        var actionName = editor.ImageChange switch
        {
            ItemImageChange.Upload => "set-substance-image",
            ItemImageChange.Remove => "remove-substance-image",
            _ => null
        };
        if (actionName is null)
        {
            return saved;
        }

        if (saved.FindAction(actionName) is not { } action)
        {
            if (editor.ImageChange == ItemImageChange.Remove)
            {
                editor.MarkImageChangeSaved();
                return saved;
            }

            throw MissingAction();
        }

        var result = await SubmitAsync(action,
            editor.CreateImageBody(SirenProperties.Read<SubstanceProperties>(saved.Properties).Version));
        editor.MarkImageChangeSaved();
        return result;
    }

    private async Task ReloadAfterSaveAsync(bool isSaved, SirenEntity? saved)
    {
        if (!isSaved)
        {
            return;
        }

        await LoadSubstancesCoreAsync(_collection?.FindLinkHref("self"));
        if (saved is not null && Substances.FirstOrDefault(substance => substance.Href == saved.FindLinkHref("self")) is { } shown)
        {
            SelectedSubstance = shown;
            KeepOnlySelectedSubstanceForPrinting();
        }

        StatusMessage = Translate("actions.completed");
    }

    private async Task ToggleArchivedAsync()
    {
        var substance = SelectedSubstance ?? throw MissingAction();
        var resource = await GetAsync(substance.Href);
        var action = resource.FindAction(substance.IsArchived ? "unarchive-substance" : "archive-substance") ?? throw MissingAction();
        if (await ConfirmAsync(substance.IsArchived ? "substances.confirmUnarchive" : "substances.confirmArchive",
                substance.IsArchived ? "skills.unarchive" : "skills.archive", substance.Name))
        {
            await SubmitAsync(action, null);
            await LoadSubstancesCoreAsync(_collection?.FindLinkHref("self"));
            StatusMessage = Translate("actions.completed");
        }
    }

    private async Task AddIngredientAsync()
    {
        var substance = await GetAsync(SelectedSubstance?.Href ?? throw MissingAction());
        var action = substance.FindAction("add-substance-ingredient") ?? throw MissingAction();
        var version = SirenProperties.Read<SubstanceProperties>(substance.Properties).Version;
        var editor = new SubstanceIngredientEditorViewModel(Localizer, Locale, "substances.addIngredient", null, 1,
            text => SearchIngredientsAsync(text, SelectedSubstance?.SubstanceId),
            editor => SubmitEditorAsync(editor, () => SubmitAsync(action, editor.CreateAddBody(version)), null));
        await editor.SearchCommand.ExecuteAsync();
        await _dialogs.ShowIngredientEditorAsync(editor);
        await ReloadDetailsAfterChangeAsync(editor.IsSaved);
    }

    /// <summary>
    /// The substances found by the text that can go into a recipe: ingredients that are not archived, other than
    /// <paramref name="substanceId"/>. The server filters by role, so the page holds only ingredients.
    /// </summary>
    private async Task<IReadOnlyList<SubstanceChoice>> SearchIngredientsAsync(string text, Guid? substanceId)
    {
        var search = (_collection ?? throw MissingAction()).FindAction("search-substances") ?? throw MissingAction();
        var found = await GetAsync(search.ToQueryHref(new Dictionary<string, string?>
        {
            ["search"] = text,
            ["role"] = SubstanceProperties.IngredientRole
        }));
        return
        [
            .. (found.Entities ?? [])
                .Select(entity => SirenProperties.Read<SubstanceProperties>(entity.Properties))
                .Where(substance => substance.SubstanceId != substanceId)
                .Select(substance => new SubstanceChoice(substance.SubstanceId, substance.Name, substance.Role))
        ];
    }

    private async Task ChangeQuantityAsync()
    {
        var ingredient = SelectedIngredient ?? throw MissingAction();
        var action = IngredientAction(ingredient, "change-ingredient-quantity");
        var version = SirenProperties.Read<SubstanceProperties>((_substance ?? throw MissingAction()).Properties).Version;
        var editor = new SubstanceIngredientEditorViewModel(Localizer, Locale, "substances.changeQuantity", ingredient.Name,
            ingredient.Quantity, null,
            editor => SubmitEditorAsync(editor, () => SubmitAsync(action, editor.CreateQuantityBody(version)), null));
        await _dialogs.ShowIngredientEditorAsync(editor);
        await ReloadDetailsAfterChangeAsync(editor.IsSaved);
    }

    private async Task RemoveIngredientAsync()
    {
        var ingredient = SelectedIngredient ?? throw MissingAction();
        var action = IngredientAction(ingredient, "remove-substance-ingredient");
        var version = SirenProperties.Read<SubstanceProperties>((_substance ?? throw MissingAction()).Properties).Version;
        if (await ConfirmAsync("substances.confirmRemoveIngredient", "substances.removeIngredient", ingredient.Name))
        {
            await SubmitAsync(action, JsonSerializer.SerializeToElement(new { version }, JsonOptions));
            await ReloadDetailsAfterChangeAsync(true);
        }
    }

    private SirenAction IngredientAction(SubstanceIngredientListItem ingredient, string name) =>
        (_substance?.Entities ?? [])
        .FirstOrDefault(entity => entity.Properties is { } properties
                                  && SirenProperties.Read<SubstanceIngredientProperties>(properties).SubstanceId == ingredient.SubstanceId)
        ?.FindAction(name) ?? throw MissingAction();

    private async Task ReloadDetailsAfterChangeAsync(bool isChanged)
    {
        if (!isChanged)
        {
            return;
        }

        await LoadDetailsCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    private async Task PreviewAsync()
    {
        if (CopiesPerSubstance() is not { } copies)
        {
            return;
        }

        var pdf = await DownloadAsync("preview-substance-cards",
            new { substanceIds = SelectedSubstanceIds(), copiesPerSubstance = copies });
        if (!await _dialogs.OpenPdfAsync(pdf, SelectedCardsFileName()))
        {
            StatusMessage = Translate("players.cardsPreviewFailed");
        }
    }

    /// <summary>
    /// Makes the copies and opens their cards. A print that got no answer keeps its identifier, so printing the same
    /// substances and count again resends it and the server returns the copies it already made instead of making more.
    /// The copies of a print whose cards could not be opened can be reprinted from the print list.
    /// </summary>
    private async Task PrintAsync()
    {
        if (CopiesPerSubstance() is not { } copies)
        {
            return;
        }

        var substanceIds = SelectedSubstanceIds();
        var fileName = SelectedCardsFileName();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            TranslatePlural("substances.confirmPrint", substanceIds.Length * copies),
            Translate("substances.printCards"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        var printId = _unansweredPrint is { } unanswered && unanswered.Copies == copies
                                                         && unanswered.SubstanceIds.SequenceEqual(substanceIds)
            ? unanswered.PrintId
            : Guid.NewGuid();
        _unansweredPrint = (printId, substanceIds, copies);
        var pdf = await DownloadAsync("print-substance-cards", new { printId, substanceIds, copiesPerSubstance = copies });
        _unansweredPrint = null;
        _printToSelect = printId;
        var result = await _dialogs.OpenPdfAsync(pdf, fileName)
            ? Translate("substances.printed")
            : Translate("substances.printedNotOpened");
        await ReportAndReloadAsync(result, LoadDetailsCoreAsync, "common.detailsNotReloaded");
    }

    private Guid[] SelectedCopyIds() => [.. Copies.Where(SelectedCopies.Contains).Select(copy => copy.CopyId)];

    private Task ReprintAsync(Guid[] copyIds) => OpenReprintAsync("reprint-substance-cards", new { copyIds });

    /// <summary>Reprints every copy of the selected print, including the copies of the other substances it covered.</summary>
    private Task ReprintSelectedPrintAsync() =>
        OpenReprintAsync("reprint-substance-print", new { printId = (SelectedPrint ?? throw MissingAction()).PrintId });

    /// <summary>The copies shown always belong to the selected substance, so its role names the file.</summary>
    private async Task OpenReprintAsync(string actionName, object body)
    {
        var pdf = await DownloadAsync(actionName, body);
        StatusMessage = await _dialogs.OpenPdfAsync(pdf, CardsFileName(_details?.Role))
            ? Translate("substances.reprinted")
            : Translate("players.cardsPreviewFailed");
    }

    private Task<byte[]> DownloadAsync(string actionName, object body) =>
        ApiClient.DownloadActionAsync(
            ApiBaseUrl,
            (_collection ?? throw MissingAction()).FindAction(actionName) ?? throw MissingAction(),
            JsonSerializer.SerializeToElement(body, JsonOptions),
            PdfMediaType,
            Locale);

    private Guid[] SelectedSubstanceIds() =>
        [.. Substances.Where(SelectedSubstances.Contains).Select(substance => substance.SubstanceId)];

    private string SelectedCardsFileName() => CardsFileName(SelectedSubstances.FirstOrDefault()?.Role);

    private static string CardsFileName(string? role) =>
        role == SubstanceProperties.IngredientRole ? IngredientCardsFileName : SubstanceCardsFileName;

    /// <summary>The typed number of copies, or <see langword="null"/> after showing why it is not valid.</summary>
    private int? CopiesPerSubstance()
    {
        var limit = SirenProperties.Read<SubstanceCollectionProperties>((_collection ?? throw MissingAction()).Properties)
            .MaximumCopiesPerSubstance;
        if (int.TryParse(CopiesPerSubstanceText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var copies)
            && copies >= 1 && copies <= limit)
        {
            return copies;
        }

        StatusMessage = Localizer.TranslateApiError("errors.invalidSubstanceCopyCount", Locale);
        return null;
    }

    private async Task ToggleCopyActiveAsync()
    {
        var copy = SelectedCopy ?? throw MissingAction();
        var copies = await GetAsync((_substance ?? throw MissingAction()).FindLinkHref(SirenRelations.SubstanceCopies)
                                    ?? throw MissingAction());
        var entity = (copies.Entities ?? []).FirstOrDefault(candidate =>
                         SirenProperties.Read<SubstanceCopyProperties>(candidate.Properties).CopyId == copy.CopyId)
                     ?? throw MissingAction();
        var action = entity.FindAction(copy.IsActive ? "deactivate-substance-copy" : "reactivate-substance-copy")
                     ?? throw MissingAction();
        if (await ConfirmAsync(copy.IsActive ? "substances.confirmDeactivateCopy" : "substances.confirmReactivateCopy",
                copy.IsActive ? "substances.deactivateCopy" : "substances.reactivateCopy", copy.QrCode))
        {
            await SubmitAsync(action, null);
            await ReloadDetailsAfterChangeAsync(true);
        }
    }

    private async Task ManageTypesAsync()
    {
        var href = (_collection ?? throw MissingAction()).FindLinkHref(SirenRelations.SubstanceTypes) ?? throw MissingAction();
        var catalog = new SubstanceTypeCatalogViewModel(ApiClient, Localizer, _dialogs, ApiBaseUrl, Locale, href);
        catalog.SessionExpired += (_, _) =>
            StatusMessage = Report(new ManagementApiException("errors.unauthorized", System.Net.HttpStatusCode.Unauthorized));
        await catalog.LoadAsync();
        await _dialogs.ShowTypeCatalogAsync(catalog);
        if (catalog.IsChanged)
        {
            await LoadSubstancesCoreAsync(_collection?.FindLinkHref("self"));
        }
    }

    private Task<bool> ConfirmAsync(string messageKey, string confirmKey, string name) =>
        _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate(messageKey), name),
            Translate(confirmKey),
            Translate("common.cancel")));

    private SubstanceListItem ToListItem(SirenSubEntity entity)
    {
        var substance = SirenProperties.Read<SubstanceProperties>(entity.Properties);
        var name = substance.IsArchived ? $"{substance.Name} {Translate("substances.archivedTag")}" : substance.Name;
        return new SubstanceListItem(substance.SubstanceId, substance.Name, substance.Role, substance.IsArchived,
            entity.Href ?? throw MissingAction(), $"{name} — {TypeName(substance.SubstanceTypeId)}");
    }

    private SubstanceIngredientListItem ToIngredientItem(SubstanceIngredientProperties ingredient)
    {
        var name = ingredient.IsArchived ? $"{ingredient.Name} {Translate("substances.archivedIngredientTag")}" : ingredient.Name;
        return new SubstanceIngredientListItem(ingredient.SubstanceId, ingredient.Name, ingredient.Quantity, ingredient.IsArchived,
            $"{ingredient.Quantity} × {name}");
    }

    private ItemCopyListItem ToCopyItem(SubstanceCopyProperties copy) =>
        new(copy.CopyId, copy.PrintId, copy.QrCode, copy.IsActive,
            $"{copy.QrCode} {Translate(copy.IsActive ? "substances.activeTag" : "substances.deactivatedTag")}");

    private ItemPrintListItem ToPrintItem(IGrouping<Guid, SubstanceCopyProperties> print)
    {
        var first = print.First();
        return new ItemPrintListItem(print.Key, string.Format(CultureInfo.CurrentCulture, Translate("substances.printSummary"),
            first.PrintedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            first.PrintedBy ?? Translate("substances.unknownAdministrator"),
            print.Count(),
            print.Count(copy => copy.IsActive)));
    }

    private string TypeName(Guid id) =>
        _types.TryGetValue(id, out var type)
            ? type.IsArchived ? $"{type.Name} {Translate("substances.archivedTypeTag")}" : type.Name
            : Translate("substances.unknownEntry");

    private string RarityName(Guid id) =>
        _rarities.TryGetValue(id, out var rarity)
            ? rarity.IsArchived ? $"{rarity.Name} {Translate("substances.archivedTag")}" : rarity.Name
            : Translate("substances.unknownEntry");

    // Clearing the list resets the ListBox selection, so after a reload only the restored row stays selected.
    private void KeepOnlySelectedSubstanceForPrinting()
    {
        foreach (var other in SelectedSubstances.Where(substance => substance != SelectedSubstance).ToArray())
        {
            SelectedSubstances.Remove(other);
        }

        if (SelectedSubstance is { } selected && !SelectedSubstances.Contains(selected))
        {
            SelectedSubstances.Add(selected);
        }
    }

    private bool CanPrint(string actionName) =>
        !IsBusy && SelectedSubstances.Count > 0 && _collection?.FindAction(actionName) is not null;

    // Edit, clone, archive and the recipe act on one substance, so they are off while several are selected.
    private bool CanChangeSubstance() =>
        CanWrite && !IsBusy && SelectedSubstance is not null && SelectedSubstances.Count <= 1 && _substance is not null;

    private bool CanChangeRecipe() => CanChangeSubstance() && HasRecipe;

    private bool CanChangeIngredient() => CanChangeRecipe() && SelectedIngredient is not null;
}
