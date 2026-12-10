using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Skills;

public sealed class SkillEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Func<SkillEditorViewModel, Task<bool>> _submit;
    private decimal? _cost = 0;
    private bool _isMultiPurchase;
    private bool _isAdvanced;
    private string _newCardFlagNames = string.Empty;
    private string? _archivedPrerequisiteWarning;
    private IReadOnlyList<SelectableOption> _talents = [];
    private IReadOnlyList<SelectableOption> _gameFlags = [];
    private IReadOnlyList<SelectableOption> _cardFlags = [];

    internal SkillEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        SkillEditorChoices choices,
        Func<SkillEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        Prerequisites = new PrerequisiteGroupsViewModel(
            choices.PrerequisiteCandidates,
            new PrerequisiteGroupLabels(
                Translate("skills.prerequisiteGroup"),
                Translate("skills.addGroup"),
                Translate("skills.addSkill"),
                Translate("skills.removeGroup"),
                Translate("skills.remove")),
            OnPrerequisitesChanged);
        ReplaceChoices(choices);
    }

    public IReadOnlyList<SelectableOption> Talents
    {
        get => _talents;
        private set
        {
            _talents = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<SelectableOption> GameFlags
    {
        get => _gameFlags;
        private set
        {
            _gameFlags = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<SelectableOption> CardFlags
    {
        get => _cardFlags;
        private set
        {
            _cardFlags = value;
            OnPropertyChanged();
        }
    }

    public PrerequisiteGroupsViewModel Prerequisites { get; }

    public string CostLabel => Translate("skills.cost");

    public string MultiPurchaseLabel => Translate("skills.multiPurchase");

    public string AdvancedLabel => Translate("skills.advanced");

    public string TalentsLabel => Translate("skills.talents");

    public string GameFlagsLabel => Translate("skills.gameFlags");

    public string CardFlagsLabel => Translate("skills.cardFlags");

    public string NewCardFlagsLabel => Translate("skills.newCardFlags");

    public string NewCardFlagsHelp => Translate("skills.newCardFlagsHelp");

    public string PrerequisitesLabel => Translate("skills.prerequisites");

    public string PrerequisitesHelp => Translate("skills.prerequisitesHelp");

    public decimal? Cost
    {
        get => _cost;
        set
        {
            if (_cost == value)
            {
                return;
            }

            _cost = value;
            OnPropertyChanged();
        }
    }

    public bool IsMultiPurchase
    {
        get => _isMultiPurchase;
        set
        {
            if (_isMultiPurchase == value)
            {
                return;
            }

            _isMultiPurchase = value;
            OnPropertyChanged();
        }
    }

    public bool IsAdvanced
    {
        get => _isAdvanced;
        set
        {
            if (_isAdvanced == value)
            {
                return;
            }

            _isAdvanced = value;
            OnPropertyChanged();
        }
    }

    /// <summary>New card flag names, one per line.</summary>
    public string NewCardFlagNames
    {
        get => _newCardFlagNames;
        set
        {
            if (_newCardFlagNames == value)
            {
                return;
            }

            _newCardFlagNames = value;
            OnPropertyChanged();
        }
    }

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
    /// Replaces the talents, flags and prerequisite skills on offer, clearing every choice made from the old ones.
    /// </summary>
    internal void ReplaceChoices(SkillEditorChoices choices)
    {
        Talents = choices.Talents;
        GameFlags = choices.GameFlags;
        CardFlags = choices.CardFlags;
        Prerequisites.ReplaceCandidates(choices.PrerequisiteCandidates);
    }

    internal bool TryCreateRequestBody(long? version, out JsonElement body)
    {
        if (Cost is not { } cost || cost != decimal.Truncate(cost) || cost < int.MinValue || cost > int.MaxValue)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidCost", Locale);
            body = default;
            return false;
        }

        body = JsonSerializer.SerializeToElement(
            new
            {
                version,
                name = Name,
                description = string.IsNullOrWhiteSpace(Description) ? null : Description,
                cost = (int)cost,
                isMultiPurchase = IsMultiPurchase,
                isAdvanced = IsAdvanced,
                talentIds = SelectedValues(Talents),
                gameFlags = SelectedValues(GameFlags),
                cardFlagIds = SelectedValues(CardFlags),
                newCardFlagNames = NewCardFlagNames
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                prerequisiteGroups = Prerequisites.ToRequest()
            },
            JsonOptions);
        return true;
    }

    private protected override Task<bool> SubmitAsync() => _submit(this);

    private static string[] SelectedValues(IEnumerable<SelectableOption> options) =>
        options.Where(option => option.IsSelected).Select(option => option.Value).ToArray();

    private void OnPrerequisitesChanged()
    {
        var archivedNames = Prerequisites.ArchivedNames;
        ArchivedPrerequisiteWarning = archivedNames.Count == 0
            ? null
            : string.Format(CultureInfo.CurrentCulture, Translate("skills.archivedPrerequisites"), string.Join(", ", archivedNames));
    }
}
