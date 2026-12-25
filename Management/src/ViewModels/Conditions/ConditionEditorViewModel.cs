using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>The dialog that creates a condition or changes its name, description and sample codes.</summary>
public sealed class ConditionEditorViewModel : CatalogEditorViewModel
{
    private const int MinimumCodeLength = 3;
    private const int MaximumCodeLength = 16;

    private readonly Func<ConditionEditorViewModel, Task<bool>> _submit;
    private string _newSampleCode = string.Empty;

    public ConditionEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        Func<ConditionEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        _submit = submit;
        AddSampleCodeCommand = new DelegateCommand(() => TryAddTypedCode());
        SampleCodes.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNoSampleCodes));
    }

    /// <summary>In alphabetical order, as the server lists them.</summary>
    public ObservableCollection<SampleCodeRowViewModel> SampleCodes { get; } = [];

    public DelegateCommand AddSampleCodeCommand { get; }

    public string NewSampleCode
    {
        get => _newSampleCode;
        set
        {
            if (_newSampleCode == value)
            {
                return;
            }

            _newSampleCode = value;
            OnPropertyChanged();
        }
    }

    public bool HasNoSampleCodes => SampleCodes.Count == 0;

    public string SampleCodesLabel => Translate("conditions.sampleCodes");

    public string SampleCodesHelp => Translate("conditions.sampleCodesHelp");

    public string NoSampleCodesText => Translate("conditions.noSampleCodes");

    public string NewSampleCodeLabel => Translate("conditions.newSampleCode");

    public string AddSampleCodeLabel => Translate("conditions.addSampleCode");

    public string RemoveLabel => Translate("conditions.remove");

    internal void ShowSampleCodes(IEnumerable<string> codes)
    {
        SampleCodes.Clear();
        foreach (var code in codes)
        {
            Insert(code);
        }
    }

    internal JsonElement CreateRequestBody(long? version)
    {
        var sampleCodes = SampleCodes.Select(row => row.Code).ToArray();
        return version is { } current
            ? JsonSerializer.SerializeToElement(new { version = current, name = Name, description = Description, sampleCodes })
            : JsonSerializer.SerializeToElement(new { name = Name, description = Description, sampleCodes });
    }

    /// <summary>A code typed but not added yet is saved too, so it is never lost without a word.</summary>
    private protected override Task<bool> SubmitAsync() =>
        TryAddTypedCode() ? _submit(this) : Task.FromResult(false);

    /// <returns>
    /// <see langword="false"/>, with an error, when the typed text is not a sample code. An empty box or a code the
    /// condition already has adds nothing.
    /// </returns>
    private bool TryAddTypedCode()
    {
        ErrorMessage = null;
        var code = NewSampleCode.Trim().ToUpperInvariant();
        if (code.Length > 0 && !IsSampleCode(code))
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidSampleCode", Locale);
            return false;
        }

        if (code.Length > 0 && SampleCodes.All(row => row.Code != code))
        {
            Insert(code);
        }

        NewSampleCode = string.Empty;
        return true;
    }

    private void Insert(string code)
    {
        var index = SampleCodes.Count(row => string.CompareOrdinal(row.Code, code) < 0);
        var removeName = string.Format(CultureInfo.CurrentCulture, Translate("conditions.removeSampleCode"), code);
        SampleCodes.Insert(index, new SampleCodeRowViewModel(code, removeName, row => SampleCodes.Remove(row)));
    }

    private static bool IsSampleCode(string code) =>
        code.Length is >= MinimumCodeLength and <= MaximumCodeLength && code.All(char.IsAsciiLetterOrDigit);
}
