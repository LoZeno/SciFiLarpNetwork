using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>
/// The dialog for a datapad's own details: name, description, access code and hacking difficulty. A new datapad may
/// leave the access code blank, and the server then chooses one. Its identifier is chosen once when the dialog opens,
/// so saving again after a failure never creates it twice.
/// </summary>
public sealed class DatapadEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<DatapadEditorViewModel, Task<bool>> _submit;
    private string _accessCode = string.Empty;
    private decimal? _hackingDifficulty = 0;

    /// <param name="version">The version an edit is based on; <see langword="null"/> for a new datapad.</param>
    internal DatapadEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        DatapadLimits limits,
        long? version,
        Func<DatapadEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Limits = limits;
        Version = version;
        _submit = submit;
    }

    /// <summary>Chosen when the dialog opens and sent with every try of a new datapad.</summary>
    public Guid DatapadId { get; } = Guid.NewGuid();

    /// <summary>The version an edit is based on; <see langword="null"/> for a new datapad.</summary>
    public long? Version { get; private set; }

    public bool IsEdit => Version is not null;

    public DatapadLimits Limits { get; }

    public static decimal MaximumLevel => DatapadLevels.Maximum;

    public string AccessCodeLabel => Translate("datapads.accessCode");

    public string AccessCodeHelp => Translate(IsEdit ? "datapads.accessCodeEditHelp" : "datapads.accessCodeHelp");

    public string HackingDifficultyLabel => Translate("datapads.hackingDifficulty");

    public string AccessCode
    {
        get => _accessCode;
        set
        {
            if (_accessCode == value)
            {
                return;
            }

            _accessCode = value;
            OnPropertyChanged();
        }
    }

    public decimal? HackingDifficulty
    {
        get => _hackingDifficulty;
        set
        {
            if (_hackingDifficulty == value)
            {
                return;
            }

            _hackingDifficulty = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// After someone else saved the datapad, the typed values are kept and the next save is based on the version now
    /// stored, so saving again is a deliberate choice to replace that change.
    /// </summary>
    internal void BaseOn(long version) => Version = version;

    internal JsonElement CreateBody() =>
        IsEdit
            ? JsonSerializer.SerializeToElement(new
            {
                version = Version,
                name = Name,
                description = Description,
                accessCode = AccessCode,
                hackingDifficulty = (int)(HackingDifficulty ?? 0)
            }, JsonOptions)
            : JsonSerializer.SerializeToElement(new
            {
                datapadId = DatapadId,
                name = Name,
                description = Description,
                accessCode = AccessCode,
                hackingDifficulty = (int)(HackingDifficulty ?? 0)
            }, JsonOptions);

    private protected override async Task<bool> SubmitAsync()
    {
        ErrorMessage = DatapadLevels.IsValid(HackingDifficulty)
            ? null
            : Localizer.TranslateApiError("errors.invalidDatapadHackingDifficulty", Locale);
        return ErrorMessage is null && await _submit(this);
    }
}
