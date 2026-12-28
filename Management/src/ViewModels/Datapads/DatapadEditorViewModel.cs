using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>
/// The dialog for a datapad's own details: name, description, access code, hacking difficulty and what players can do
/// with it (SPEC-66). A new datapad is read-only until the administrator chooses otherwise. A new datapad may
/// leave the access code blank, and the server then chooses one. Its identifier is chosen once when the dialog opens,
/// so saving again after a failure never creates it twice.
/// </summary>
public sealed class DatapadEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<DatapadEditorViewModel, Task<bool>> _submit;
    private string _accessCode = string.Empty;
    private decimal? _hackingDifficulty = 0;
    private bool _isReadWrite;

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

    public string AccessLabel => Translate("datapads.access");

    public string ReadOnlyLabel => Translate("datapads.readOnly");

    public string ReadWriteLabel => Translate("datapads.readWrite");

    public string ReadWriteHelp => Translate("datapads.readWriteHelp");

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

    /// <summary>Whether players may delete, encrypt and copy files to the datapad.</summary>
    public bool IsReadWrite
    {
        get => _isReadWrite;
        set
        {
            if (_isReadWrite == value)
            {
                return;
            }

            _isReadWrite = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsReadOnly));
        }
    }

    /// <summary>The other choice, for its own radio button.</summary>
    public bool IsReadOnly
    {
        get => !IsReadWrite;
        set => IsReadWrite = !value;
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
                hackingDifficulty = (int)(HackingDifficulty ?? 0),
                isReadWrite = IsReadWrite
            }, JsonOptions)
            : JsonSerializer.SerializeToElement(new
            {
                datapadId = DatapadId,
                name = Name,
                description = Description,
                accessCode = AccessCode,
                hackingDifficulty = (int)(HackingDifficulty ?? 0),
                isReadWrite = IsReadWrite
            }, JsonOptions);

    private protected override async Task<bool> SubmitAsync()
    {
        ErrorMessage = DatapadLevels.IsValid(HackingDifficulty)
            ? null
            : Localizer.TranslateApiError("errors.invalidDatapadHackingDifficulty", Locale);
        return ErrorMessage is null && await _submit(this);
    }
}
