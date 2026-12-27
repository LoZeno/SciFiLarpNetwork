using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api.HackingPlugs;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>
/// The dialog that creates or changes a plug. It shows only the numbers that the chosen kind and usage mode have; the
/// server checks their limits.
/// </summary>
public sealed class HackingPlugEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<HackingPlugEditorViewModel, Task<bool>> _submit;
    private HackingPlugProperties? _saved;
    private HackingPlugOption _selectedKind;
    private HackingPlugOption _selectedUsageMode;
    private string _levelText = string.Empty;
    private string _boostLevelsText = string.Empty;
    private string _ceilingText = string.Empty;
    private string _remainingUsesText = "1";

    public HackingPlugEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        Func<HackingPlugEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        Kinds = [Option(HackingPlugProperties.Guarantee), Option(HackingPlugProperties.Boost)];
        UsageModes =
        [
            Option(HackingPlugProperties.SingleUse), Option(HackingPlugProperties.Limited), Option(HackingPlugProperties.Permanent)
        ];
        _selectedKind = Kinds[0];
        _selectedUsageMode = UsageModes[0];
    }

    public IReadOnlyList<HackingPlugOption> Kinds { get; }

    public IReadOnlyList<HackingPlugOption> UsageModes { get; }

    public HackingPlugOption SelectedKind
    {
        get => _selectedKind;
        set
        {
            if (_selectedKind == value)
            {
                return;
            }

            _selectedKind = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsGuarantee));
            OnPropertyChanged(nameof(IsBoost));
            OnPropertyChanged(nameof(KindHelp));
        }
    }

    /// <summary>A plug that takes another mode starts with that mode's full uses.</summary>
    public HackingPlugOption SelectedUsageMode
    {
        get => _selectedUsageMode;
        set
        {
            if (_selectedUsageMode == value)
            {
                return;
            }

            _selectedUsageMode = value;
            RemainingUsesText = _saved is { } saved && saved.UsageMode == value.Value ? Text(saved.RemainingUses)
                : value.Value == HackingPlugProperties.SingleUse ? "1"
                : string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasRemainingUses));
        }
    }

    public string LevelText
    {
        get => _levelText;
        set => SetText(ref _levelText, value, nameof(LevelText));
    }

    public string BoostLevelsText
    {
        get => _boostLevelsText;
        set => SetText(ref _boostLevelsText, value, nameof(BoostLevelsText));
    }

    public string CeilingText
    {
        get => _ceilingText;
        set => SetText(ref _ceilingText, value, nameof(CeilingText));
    }

    public string RemainingUsesText
    {
        get => _remainingUsesText;
        set => SetText(ref _remainingUsesText, value, nameof(RemainingUsesText));
    }

    public bool IsGuarantee => SelectedKind.Value == HackingPlugProperties.Guarantee;

    public bool IsBoost => !IsGuarantee;

    public bool HasRemainingUses => SelectedUsageMode.Value != HackingPlugProperties.Permanent;

    public string KindLabel => Translate("hackingPlugs.kind");

    public string KindHelp => Translate(IsGuarantee ? "hackingPlugs.guaranteeHelp" : "hackingPlugs.boostHelp");

    public string LevelLabel => Translate("hackingPlugs.level");

    public string BoostLevelsLabel => Translate("hackingPlugs.boostLevels");

    public string CeilingLabel => Translate("hackingPlugs.ceilingDifficulty");

    public string UsageModeLabel => Translate("hackingPlugs.usageMode");

    public string RemainingUsesLabel => Translate("hackingPlugs.remainingUses");

    internal void Show(HackingPlugProperties plug)
    {
        _saved = plug;
        Name = plug.Name;
        SelectedKind = Kinds.Single(kind => kind.Value == plug.Kind);
        LevelText = Text(plug.Level);
        BoostLevelsText = plug.BoostLevels?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
        CeilingText = Text(plug.CeilingDifficulty);
        SelectedUsageMode = UsageModes.Single(mode => mode.Value == plug.UsageMode);
        RemainingUsesText = Text(plug.RemainingUses);
    }

    internal JsonElement CreateBody(Guid plugId) => Body(new Dictionary<string, object?> { ["plugId"] = plugId });

    internal JsonElement CreateUpdateBody(long version) => Body(new Dictionary<string, object?> { ["version"] = version });

    private protected override Task<bool> SubmitAsync()
    {
        var error = IsGuarantee && WholeNumber(LevelText) is null ? "errors.invalidPlugLevel"
            : IsBoost && Fraction(BoostLevelsText) is null ? "errors.invalidPlugBoost"
            : IsBoost && WholeNumber(CeilingText) is null ? "errors.invalidPlugCeiling"
            : HasRemainingUses && WholeNumber(RemainingUsesText) is null ? "errors.invalidPlugUses"
            : null;
        if (error is null)
        {
            return _submit(this);
        }

        ErrorMessage = Localizer.TranslateApiError(error, Locale);
        return Task.FromResult(false);
    }

    private JsonElement Body(Dictionary<string, object?> fields)
    {
        fields["name"] = Name;
        fields["kind"] = SelectedKind.Value;
        fields["level"] = IsGuarantee ? WholeNumber(LevelText) : null;
        fields["boostLevels"] = IsBoost ? Fraction(BoostLevelsText) : null;
        fields["ceilingDifficulty"] = IsBoost ? WholeNumber(CeilingText) : null;
        fields["usageMode"] = SelectedUsageMode.Value;
        fields["remainingUses"] = HasRemainingUses ? WholeNumber(RemainingUsesText) : null;
        return JsonSerializer.SerializeToElement(fields, JsonOptions);
    }

    private HackingPlugOption Option(string value) => new(value, Translate($"hackingPlugs.{value}"));

    private void SetText(ref string field, string value, string propertyName)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }

    private static string Text(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static int? WholeNumber(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Reads a comma and a point both as the decimal sign, whatever the language, so 1.5 never becomes 15.</summary>
    private static decimal? Fraction(string text) =>
        decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
