using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <summary>
/// The talent dialog: name, description, and the three optional prerequisites. A character must belong to one of the
/// chosen species and one of the chosen character types, and meet every talent group; an empty list sets no
/// requirement.
/// </summary>
public sealed class TalentEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Func<TalentEditorViewModel, Task<bool>> _submit;
    private Dictionary<string, PrerequisiteCandidate> _categories = [];
    private IReadOnlyList<SelectableOption> _species = [];
    private IReadOnlyList<SelectableOption> _characterTypes = [];
    private string? _archivedPrerequisiteWarning;

    public TalentEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        TalentEditorChoices choices,
        Func<TalentEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        Prerequisites = new PrerequisiteGroupsViewModel(
            choices.Talents,
            new PrerequisiteGroupLabels(
                Translate("skills.prerequisiteGroup"),
                Translate("skills.addGroup"),
                Translate("talents.addTalent"),
                Translate("skills.removeGroup"),
                Translate("skills.remove")),
            UpdateArchivedWarning);
        ReplaceChoices(choices);
    }

    public IReadOnlyList<SelectableOption> Species
    {
        get => _species;
        private set
        {
            _species = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasNoSpecies));
        }
    }

    public IReadOnlyList<SelectableOption> CharacterTypes
    {
        get => _characterTypes;
        private set
        {
            _characterTypes = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasNoCharacterTypes));
        }
    }

    public PrerequisiteGroupsViewModel Prerequisites { get; }

    public string SpeciesLabel => Translate("talents.species");

    public string CharacterTypesLabel => Translate("talents.characterTypes");

    public string CategoriesHelp => Translate("talents.categoriesHelp");

    public string NoSpeciesText => Translate("talents.noSpecies");

    public string NoCharacterTypesText => Translate("talents.noCharacterTypes");

    public bool HasNoSpecies => Species.Count == 0;

    public bool HasNoCharacterTypes => CharacterTypes.Count == 0;

    public string PrerequisitesLabel => Translate("talents.prerequisites");

    public string PrerequisitesHelp => Translate("talents.prerequisitesHelp");

    public string? ArchivedPrerequisiteWarning
    {
        get => _archivedPrerequisiteWarning;
        private set
        {
            if (_archivedPrerequisiteWarning == value)
            {
                return;
            }

            _archivedPrerequisiteWarning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasArchivedPrerequisiteWarning));
        }
    }

    public bool HasArchivedPrerequisiteWarning => ArchivedPrerequisiteWarning is not null;

    /// <summary>
    /// Replaces the species, character types and prerequisite talents on offer, clearing every choice made from the
    /// old ones.
    /// </summary>
    internal void ReplaceChoices(TalentEditorChoices choices)
    {
        _categories = choices.Species.Concat(choices.CharacterTypes)
            .ToDictionary(candidate => candidate.Id.ToString("D"), StringComparer.Ordinal);
        Species = ToOptions(choices.Species);
        CharacterTypes = ToOptions(choices.CharacterTypes);
        Prerequisites.ReplaceCandidates(choices.Talents);
    }

    internal JsonElement CreateRequestBody(long? version) =>
        JsonSerializer.SerializeToElement(
            new
            {
                version,
                name = Name,
                description = string.IsNullOrWhiteSpace(Description) ? null : Description,
                speciesIds = SelectedValues(Species),
                characterTypeIds = SelectedValues(CharacterTypes),
                prerequisiteGroups = Prerequisites.ToRequest()
            },
            JsonOptions);

    private protected override Task<bool> SubmitAsync() => _submit(this);

    private static string[] SelectedValues(IEnumerable<SelectableOption> options) =>
        options.Where(option => option.IsSelected).Select(option => option.Value).ToArray();

    private SelectableOption[] ToOptions(IEnumerable<PrerequisiteCandidate> candidates)
    {
        var options = candidates.Select(candidate => new SelectableOption(candidate.Id.ToString("D"), candidate.DisplayName)).ToArray();
        foreach (var option in options)
        {
            option.PropertyChanged += OnOptionChanged;
        }

        return options;
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelectableOption.IsSelected))
        {
            UpdateArchivedWarning();
        }
    }

    private void UpdateArchivedWarning()
    {
        var archivedNames = Species.Concat(CharacterTypes)
            .Where(option => option.IsSelected)
            .Select(option => _categories[option.Value])
            .Where(candidate => candidate.IsArchived)
            .Select(candidate => candidate.Name)
            .Concat(Prerequisites.ArchivedNames)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        ArchivedPrerequisiteWarning = archivedNames.Length == 0
            ? null
            : string.Format(CultureInfo.CurrentCulture, Translate("skills.archivedPrerequisites"), string.Join(", ", archivedNames));
    }
}
