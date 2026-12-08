using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>The species or character-type dialog: name, optional talent limit, and optional baseline talent.</summary>
public sealed class CharacterCategoryEditorViewModel : CatalogEditorViewModel
{
    private const int MaxTalentLimit = 99;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Func<CharacterCategoryEditorViewModel, Task<bool>> _submit;
    private decimal? _talentLimit;
    private BaselineTalentChoice _selectedBaselineTalent;

    /// <param name="baselineTalents">The talents that may be chosen; the editor adds the "None" choice first.</param>
    internal CharacterCategoryEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        IReadOnlyList<BaselineTalentChoice> baselineTalents,
        Func<CharacterCategoryEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        var none = Translate("characterCategories.noBaselineTalent");
        BaselineTalents = [new BaselineTalentChoice(null, none, false, none), .. baselineTalents];
        _selectedBaselineTalent = BaselineTalents[0];
    }

    public IReadOnlyList<BaselineTalentChoice> BaselineTalents { get; }

    public string TalentLimitLabel => Translate("characterCategories.talentLimit");

    public string TalentLimitHelp => Translate("characterCategories.talentLimitHelp");

    public string BaselineTalentLabel => Translate("characterCategories.baselineTalent");

    public string BaselineTalentHelp => Translate("characterCategories.baselineTalentHelp");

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

    public string? BaselineTalentWarning => SelectedBaselineTalent.IsArchived
        ? string.Format(CultureInfo.CurrentCulture, Translate("characterCategories.baselineTalentArchivedWarning"), SelectedBaselineTalent.Name)
        : null;

    public bool HasBaselineTalentWarning => BaselineTalentWarning is not null;

    internal void SelectBaselineTalent(Guid? talentId) =>
        SelectedBaselineTalent = BaselineTalents.FirstOrDefault(choice => choice.TalentId == talentId) ?? BaselineTalents[0];

    internal bool TryCreateRequestBody(long? version, out JsonElement body)
    {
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
}
