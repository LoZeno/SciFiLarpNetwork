using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Conditions;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>
/// The conditions screen: a searchable, paged character list, and the selected character's conditions with their
/// descriptions. It follows only the links and actions the API advertises, so readers see no change commands and the
/// server still authorizes and validates every change.
/// </summary>
public sealed class ConditionScreenViewModel : ScreenViewModel
{
    private readonly IConditionDialogService _dialogs;
    private readonly string _conditionsHref;
    private readonly AsyncCommand _reloadCharactersCommand;
    private readonly AsyncCommand _loadConditionsCommand;
    private SirenEntity? _catalog;
    private SirenEntity? _characterPage;
    private SirenEntity? _characterConditions;
    private ConditionCharacterListItem? _selectedCharacter;
    private CharacterConditionListItem? _selectedCondition;
    private string _characterSearch = string.Empty;
    private string? _activeSearch;
    private bool _showArchivedCharacters;
    private int _characterLoadGeneration;
    private int _conditionLoadGeneration;

    public ConditionScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IConditionDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string conditionsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _conditionsHref = conditionsHref;
        _reloadCharactersCommand = new AsyncCommand(() => RunAsync(() => ShowCharactersAsync(null)), HandleUnexpectedFailure);
        _loadConditionsCommand = new AsyncCommand(() => RunAsync(LoadConditionsCoreAsync), HandleUnexpectedFailure);
        SearchCommand = new AsyncCommand(() => RunAsync(SearchAsync), HandleUnexpectedFailure,
            () => !IsBusy && !string.IsNullOrWhiteSpace(CharacterSearch));
        ClearSearchCommand = new AsyncCommand(() => RunAsync(ClearSearchAsync), HandleUnexpectedFailure,
            () => !IsBusy && _activeSearch is not null);
        PreviousCommand = new AsyncCommand(
            () => RunAsync(() => ShowCharactersAsync(_characterPage?.FindLinkHref(SirenRelations.Previous))),
            HandleUnexpectedFailure,
            () => !IsBusy && _characterPage?.FindLinkHref(SirenRelations.Previous) is not null);
        NextCommand = new AsyncCommand(
            () => RunAsync(() => ShowCharactersAsync(_characterPage?.FindLinkHref(SirenRelations.Next))),
            HandleUnexpectedFailure,
            () => !IsBusy && _characterPage?.FindLinkHref(SirenRelations.Next) is not null);
        AssignCommand = new AsyncCommand(() => RunAsync(AssignAsync), HandleUnexpectedFailure,
            () => !IsBusy && _characterConditions?.FindAction("assign-condition") is not null);
        RemoveCommand = new AsyncCommand(() => RunAsync(RemoveAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedCondition is not null && _characterConditions?.FindAction("remove-condition") is not null);
        CatalogCommand = new AsyncCommand(() => RunAsync(OpenCatalogAsync), HandleUnexpectedFailure, () => !IsBusy && IsLoaded);
    }

    public AsyncCommand SearchCommand { get; }

    public AsyncCommand ClearSearchCommand { get; }

    public AsyncCommand PreviousCommand { get; }

    public AsyncCommand NextCommand { get; }

    public AsyncCommand AssignCommand { get; }

    public AsyncCommand RemoveCommand { get; }

    public AsyncCommand CatalogCommand { get; }

    public ObservableCollection<ConditionCharacterListItem> Characters { get; } = [];

    public ObservableCollection<CharacterConditionListItem> Conditions { get; } = [];

    public ConditionCharacterListItem? SelectedCharacter
    {
        get => _selectedCharacter;
        set
        {
            if (_selectedCharacter == value)
            {
                return;
            }

            _selectedCharacter = value;
            NotifySelectedCharacterChanged();
            _loadConditionsCommand.Execute(null);
        }
    }

    public CharacterConditionListItem? SelectedCondition
    {
        get => _selectedCondition;
        set
        {
            if (_selectedCondition == value)
            {
                return;
            }

            _selectedCondition = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedDescription));
            RemoveCommand.NotifyCanExecuteChanged();
        }
    }

    public string CharacterSearch
    {
        get => _characterSearch;
        set
        {
            if (_characterSearch == value)
            {
                return;
            }

            _characterSearch = value;
            OnPropertyChanged();
            SearchCommand.NotifyCanExecuteChanged();
        }
    }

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
            _reloadCharactersCommand.Execute(null);
        }
    }

    public string CharactersHeading => Translate(_activeSearch is null ? "players.characters" : "players.characterResults");

    public string ConditionsHeading => Translate("conditions.conditions");

    public string SearchLabel => Translate("players.search");

    public string CharacterSearchLabel => Translate("players.searchCharacters");

    public string ClearSearchLabel => Translate("conditions.clearSearch");

    public string ShowArchivedCharactersLabel => Translate("characters.showArchived");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string AssignLabel => Translate("conditions.assignEllipsis");

    public string RemoveLabel => Translate("conditions.remove");

    public string CatalogLabel => Translate("conditions.catalogEllipsis");

    public string DescriptionLabel => Translate("conditions.description");

    public string SelectedDescription => SelectedCondition?.Description ?? string.Empty;

    public string CharacterPage { get; private set; } = string.Empty;

    public bool HasCharacterPage => CharacterPage.Length > 0;

    public string? CharactersPlaceholder => Characters.Count == 0 ? Translate("common.noResults") : null;

    public bool HasCharactersPlaceholder => CharactersPlaceholder is not null;

    public string? ConditionsPlaceholder => SelectedCharacter is null
        ? Translate("conditions.selectCharacter")
        : Conditions.Count == 0 ? Translate("conditions.noConditions") : null;

    public bool HasConditionsPlaceholder => ConditionsPlaceholder is not null;

    public override Task LoadAsync() => RunAsync(LoadCoreAsync);

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(CharactersHeading), nameof(ConditionsHeading), nameof(SearchLabel), nameof(CharacterSearchLabel),
                     nameof(ClearSearchLabel), nameof(ShowArchivedCharactersLabel), nameof(PreviousLabel), nameof(NextLabel),
                     nameof(AssignLabel), nameof(RemoveLabel), nameof(CatalogLabel), nameof(DescriptionLabel)
                 })
        {
            OnPropertyChanged(name);
        }

        _reloadCharactersCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     SearchCommand, ClearSearchCommand, PreviousCommand, NextCommand, AssignCommand, RemoveCommand, CatalogCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private async Task LoadCoreAsync()
    {
        var catalog = await GetAsync(_conditionsHref);
        _catalog = catalog;
        IsLoaded = true;
        CanWrite = catalog.FindAction("create-condition") is not null;
        await ShowCharactersAsync(null);
    }

    /// <summary>
    /// Shows a page of characters: <paramref name="href"/> when given; otherwise the first page of the active search, or
    /// of every character, with the archive filter applied.
    /// </summary>
    private async Task ShowCharactersAsync(string? href)
    {
        var generation = ++_characterLoadGeneration;
        var page = await GetAsync(href ?? await FirstCharacterPageHrefAsync());
        if (generation != _characterLoadGeneration)
        {
            return;
        }

        _characterPage = page;
        var selectedId = SelectedCharacter?.CharacterId;
        ReplaceAll(Characters, (page.Entities ?? []).Select(ToCharacterItem));
        CharacterPage = PageText(SirenProperties.Read<RosterCollectionProperties>(page.Properties));
        OnPropertyChanged(nameof(CharacterPage));
        OnPropertyChanged(nameof(HasCharacterPage));
        OnPropertyChanged(nameof(CharactersPlaceholder));
        OnPropertyChanged(nameof(HasCharactersPlaceholder));
        _selectedCharacter = Characters.FirstOrDefault(character => character.CharacterId == selectedId);
        NotifySelectedCharacterChanged();
        NotifyCommandsChanged();
        await LoadConditionsCoreAsync();
    }

    private async Task<string> FirstCharacterPageHrefAsync()
    {
        var charactersHref = (_catalog ?? throw MissingAction()).FindLinkHref(SirenRelations.Characters) ?? throw MissingAction();
        if (_activeSearch is null && !ShowArchivedCharacters)
        {
            return charactersHref;
        }

        var search = (await GetAsync(charactersHref)).FindAction("search-characters") ?? throw MissingAction();
        return search.ToQueryHref(new Dictionary<string, string?>
        {
            ["search"] = _activeSearch,
            ["includeArchived"] = ShowArchivedCharacters ? "true" : null
        });
    }

    private async Task SearchAsync()
    {
        _activeSearch = CharacterSearch.Trim();
        OnPropertyChanged(nameof(CharactersHeading));
        await ShowCharactersAsync(null);
    }

    private async Task ClearSearchAsync()
    {
        _activeSearch = null;
        CharacterSearch = string.Empty;
        OnPropertyChanged(nameof(CharactersHeading));
        await ShowCharactersAsync(null);
    }

    private async Task LoadConditionsCoreAsync()
    {
        var generation = ++_conditionLoadGeneration;
        SirenEntity? conditions = null;
        if (SelectedCharacter is { } character)
        {
            conditions = await GetAsync(character.ConditionsHref);
            if (generation != _conditionLoadGeneration)
            {
                return;
            }
        }

        ShowConditions(conditions);
    }

    private void ShowConditions(SirenEntity? conditions)
    {
        _characterConditions = conditions;
        var selectedId = SelectedCondition?.ConditionId;
        var items = conditions is null
            ? []
            : SirenProperties.Read<CharacterConditionsProperties>(conditions.Properties).Conditions.Select(ToConditionItem).ToArray();
        ReplaceAll(Conditions, items);
        SelectedCondition = items.FirstOrDefault(item => item.ConditionId == selectedId);
        OnPropertyChanged(nameof(ConditionsPlaceholder));
        OnPropertyChanged(nameof(HasConditionsPlaceholder));
        NotifyCommandsChanged();
    }

    private async Task AssignAsync()
    {
        var current = _characterConditions ?? throw MissingAction();
        var properties = SirenProperties.Read<CharacterConditionsProperties>(current.Properties);
        var assigned = properties.Conditions.Select(condition => condition.ConditionId).ToHashSet();
        var choices = (await GetAsync(_conditionsHref)).Entities ?? [];
        var options = choices
            .Select(entity => SirenProperties.Read<ConditionProperties>(entity.Properties))
            .Where(condition => !condition.IsArchived && !assigned.Contains(condition.ConditionId))
            .Select(condition => new ConditionListItem(condition.ConditionId, condition.Name, condition.Description,
                condition.IsArchived, string.Empty, condition.Name))
            .ToArray();
        var dialog = new ConditionAssignViewModel(Localizer, Locale, properties.CharacterName, options,
            (assign, condition) => SubmitAssignmentAsync(assign, properties.CharacterName, condition));
        await _dialogs.ShowAssignAsync(dialog);
        if (dialog.IsAssigned)
        {
            StatusMessage = Translate("actions.completed");
        }
    }

    private async Task<bool> SubmitAssignmentAsync(ConditionAssignViewModel dialog, string characterName,
        ConditionListItem condition)
    {
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate("conditions.confirmAssign"), condition.Name, characterName),
            Translate("conditions.assign"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return false;
        }

        try
        {
            await ChangeAssignmentAsync("assign-condition", condition.ConditionId);
            return true;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            dialog.ErrorMessage = Report(failure);
            await ReloadConditionsAfterFailureAsync();
            return false;
        }
    }

    private async Task RemoveAsync()
    {
        var condition = SelectedCondition ?? throw MissingAction();
        var characterName = SirenProperties.Read<CharacterConditionsProperties>(
            (_characterConditions ?? throw MissingAction()).Properties).CharacterName;
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate("conditions.confirmRemove"), condition.Name, characterName),
            Translate("conditions.remove"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        try
        {
            await ChangeAssignmentAsync("remove-condition", condition.ConditionId);
            StatusMessage = Translate("actions.completed");
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            var message = Report(failure);
            await ReloadConditionsAfterFailureAsync();
            StatusMessage = message;
        }
    }

    /// <summary>Submits an assignment change against the shown character version and shows the saved conditions.</summary>
    private async Task ChangeAssignmentAsync(string actionName, Guid conditionId)
    {
        var current = _characterConditions ?? throw MissingAction();
        var action = current.FindAction(actionName) ?? throw MissingAction();
        var version = SirenProperties.Read<CharacterConditionsProperties>(current.Properties).Version;
        var saved = await SubmitAsync(action, JsonSerializer.SerializeToElement(new { version, conditionId }));
        ++_conditionLoadGeneration;
        ShowConditions(saved);
    }

    /// <summary>Loads the latest conditions after a failed change, so a retry starts from the current version.</summary>
    private async Task ReloadConditionsAfterFailureAsync()
    {
        try
        {
            await LoadConditionsCoreAsync();
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            StatusMessage = Report(failure);
        }
    }

    private async Task OpenCatalogAsync()
    {
        var catalog = new ConditionCatalogViewModel(ApiClient, Localizer, _dialogs, ApiBaseUrl, Locale, _conditionsHref);
        catalog.SessionExpired += (_, _) =>
            StatusMessage = Report(new ManagementApiException("errors.unauthorized", System.Net.HttpStatusCode.Unauthorized));
        await catalog.LoadAsync();
        await _dialogs.ShowCatalogAsync(catalog);
        if (catalog.IsChanged)
        {
            await LoadConditionsCoreAsync();
        }
    }

    private void NotifySelectedCharacterChanged()
    {
        OnPropertyChanged(nameof(SelectedCharacter));
        OnPropertyChanged(nameof(ConditionsPlaceholder));
        OnPropertyChanged(nameof(HasConditionsPlaceholder));
    }

    private string PageText(RosterCollectionProperties page) =>
        string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);

    private ConditionCharacterListItem ToCharacterItem(SirenSubEntity entity)
    {
        var character = SirenProperties.Read<CharacterProperties>(entity.Properties);
        var name = $"#{character.Number} {character.Name} — {character.PlayerDisplayName}";
        return new ConditionCharacterListItem(
            character.CharacterId,
            entity.FindLinkHref(SirenRelations.CharacterConditions) ?? throw MissingAction(),
            character.IsArchived ? $"{name} {Translate("characters.archivedTag")}" : name);
    }

    private CharacterConditionListItem ToConditionItem(CharacterConditionProperties condition) =>
        new(
            condition.ConditionId,
            condition.Name,
            condition.Description,
            condition.IsArchived ? $"{condition.Name} {Translate("conditions.archivedTag")}" : condition.Name,
            condition.AssignedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
}
