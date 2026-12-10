using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>
/// The species or character-type dialog. A species has a name and baseline skills with their counts; a character type
/// has a name, an optional talent limit, and an optional baseline talent.
/// </summary>
public sealed class CharacterCategoryEditorViewModel : CatalogEditorViewModel
{
    private const int MaxTalentLimit = 99;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Func<CharacterCategoryEditorViewModel, Task<bool>> _submit;
    private IReadOnlyList<BaselineSkillChoice> _skillChoices = [];
    private IReadOnlyList<BaselineTalentChoice> _baselineTalents = [];
    private decimal? _talentLimit;
    private BaselineTalentChoice _selectedBaselineTalent = null!;
    private BaselineSkillChoice? _selectedNewSkill;

    /// <param name="isSpecies">Whether the dialog edits a species rather than a character type.</param>
    /// <param name="baselineTalents">The talents a character type may give; the editor adds the "None" choice first.</param>
    /// <param name="baselineSkills">The skills a species may give.</param>
    internal CharacterCategoryEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        bool isSpecies,
        IReadOnlyList<BaselineTalentChoice> baselineTalents,
        IReadOnlyList<BaselineSkillChoice> baselineSkills,
        Func<CharacterCategoryEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        IsSpecies = isSpecies;
        AddBaselineSkillCommand = new DelegateCommand(AddBaselineSkill, () => SelectedNewSkill is not null);
        ReplaceChoices(baselineTalents, baselineSkills);
    }

    public bool IsSpecies { get; }

    public bool IsCharacterType => !IsSpecies;

    public IReadOnlyList<BaselineTalentChoice> BaselineTalents
    {
        get => _baselineTalents;
        private set
        {
            _baselineTalents = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<BaselineSkillRowViewModel> BaselineSkills { get; } = [];

    /// <summary>Skills not archived and not given yet.</summary>
    public ObservableCollection<BaselineSkillChoice> AvailableSkills { get; } = [];

    public DelegateCommand AddBaselineSkillCommand { get; }

    public string TalentLimitLabel => Translate("characterCategories.talentLimit");

    public string TalentLimitHelp => Translate("characterCategories.talentLimitHelp");

    public string BaselineTalentLabel => Translate("characterCategories.baselineTalent");

    public string BaselineTalentHelp => Translate("characterCategories.baselineTalentHelp");

    public string BaselineSkillsLabel => Translate("characterCategories.baselineSkills");

    public string BaselineSkillsHelp => Translate("characterCategories.baselineSkillsHelp");

    public string NewBaselineSkillLabel => Translate("characterCategories.newBaselineSkill");

    public string AddBaselineSkillLabel => Translate("characterCategories.addBaselineSkill");

    public string CountLabel => Translate("characterSkills.count");

    public string RemoveLabel => Translate("skills.remove");

    public string? NoBaselineSkillsText => BaselineSkills.Count == 0 ? Translate("characterCategories.noBaselineSkills") : null;

    public bool HasNoBaselineSkills => NoBaselineSkillsText is not null;

    /// <summary><see langword="null"/> is no limit.</summary>
    public decimal? TalentLimit
    {
        get => _talentLimit;
        set
        {
            if (_talentLimit == value)
            {
                return;
            }

            _talentLimit = value;
            OnPropertyChanged();
        }
    }

    public BaselineTalentChoice SelectedBaselineTalent
    {
        get => _selectedBaselineTalent;
        set
        {
            if (_selectedBaselineTalent == value)
            {
                return;
            }

            _selectedBaselineTalent = value ?? BaselineTalents[0];
            OnPropertyChanged();
            OnPropertyChanged(nameof(BaselineTalentWarning));
            OnPropertyChanged(nameof(HasBaselineTalentWarning));
        }
    }

    public BaselineSkillChoice? SelectedNewSkill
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
            AddBaselineSkillCommand.NotifyCanExecuteChanged();
        }
    }

    public string? BaselineTalentWarning => SelectedBaselineTalent.IsArchived
        ? string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.baselineTalentArchivedWarning"), SelectedBaselineTalent.Name)
        : null;

    public bool HasBaselineTalentWarning => BaselineTalentWarning is not null;

    /// <summary>
    /// Replaces the talents and skills on offer, clearing the baseline talent and skills chosen from the old ones.
    /// </summary>
    /// <param name="baselineTalents">The talents a character type may give; the editor adds the "None" choice first.</param>
    /// <param name="baselineSkills">The skills a species may give.</param>
    internal void ReplaceChoices(IReadOnlyList<BaselineTalentChoice> baselineTalents, IReadOnlyList<BaselineSkillChoice> baselineSkills)
    {
        var none = Translate("characterCategories.noBaselineTalent");
        BaselineTalents = [new BaselineTalentChoice(null, none, false, none), .. baselineTalents];
        SelectedBaselineTalent = BaselineTalents[0];
        _skillChoices = baselineSkills;
        ShowBaselineSkills([]);
    }

    internal void SelectBaselineTalent(Guid? talentId) =>
        SelectedBaselineTalent = BaselineTalents.FirstOrDefault(choice => choice.TalentId == talentId) ?? BaselineTalents[0];

    /// <summary>Replaces the baseline skill rows; a skill missing from the choices is skipped.</summary>
    internal void ShowBaselineSkills(IEnumerable<(Guid SkillId, int Count)> skills)
    {
        BaselineSkills.Clear();
        foreach (var (skillId, count) in skills)
        {
            if (_skillChoices.FirstOrDefault(choice => choice.SkillId == skillId) is { } choice)
            {
                BaselineSkills.Add(new BaselineSkillRowViewModel(choice, count, savedCount: count, RemoveBaselineSkill));
            }
        }

        RefreshAvailableSkills();
    }

    internal bool TryCreateRequestBody(long? version, out JsonElement body)
    {
        if (IsSpecies)
        {
            return TryCreateSpeciesBody(version, out body);
        }

        if (TalentLimit is { } limit && (limit != decimal.Truncate(limit) || limit < 0 || limit > MaxTalentLimit))
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidTalentLimit", Locale);
            body = default;
            return false;
        }

        body = JsonSerializer.SerializeToElement(
            new
            {
                version,
                name = Name,
                talentLimit = TalentLimit is { } value ? (int?)value : null,
                baselineTalentId = SelectedBaselineTalent.TalentId
            },
            JsonOptions);
        return true;
    }

    private protected override Task<bool> SubmitAsync() => _submit(this);

    private bool TryCreateSpeciesBody(long? version, out JsonElement body)
    {
        if (BaselineSkills.Any(row => row.ValidCount is null))
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidBaselineSkills", Locale);
            body = default;
            return false;
        }

        body = JsonSerializer.SerializeToElement(
            new
            {
                version,
                name = Name,
                baselineSkills = BaselineSkills.Select(row => new { skillId = row.SkillId, count = row.ValidCount }).ToArray()
            },
            JsonOptions);
        return true;
    }

    private void AddBaselineSkill()
    {
        var choice = SelectedNewSkill ?? throw new InvalidOperationException("No skill is selected.");
        BaselineSkills.Add(new BaselineSkillRowViewModel(choice, 1, savedCount: 0, RemoveBaselineSkill));
        RefreshAvailableSkills();
    }

    private void RemoveBaselineSkill(BaselineSkillRowViewModel row)
    {
        BaselineSkills.Remove(row);
        RefreshAvailableSkills();
    }

    private void RefreshAvailableSkills()
    {
        var given = BaselineSkills.Select(row => row.SkillId).ToHashSet();
        AvailableSkills.Clear();
        foreach (var choice in _skillChoices.Where(choice => !choice.IsArchived && !given.Contains(choice.SkillId)))
        {
            AvailableSkills.Add(choice);
        }

        SelectedNewSkill = AvailableSkills.FirstOrDefault();
        OnPropertyChanged(nameof(NoBaselineSkillsText));
        OnPropertyChanged(nameof(HasNoBaselineSkills));
    }
}
