using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>
/// The dialog for a file: its title, the folder it is in, its encryption level, and its Markdown text in the shared
/// <see cref="ContentBodyEditor"/>. Choosing another folder moves it. A new file's identifier is chosen once when the
/// dialog opens, so saving again after a failure never adds it twice.
/// </summary>
public sealed class DatapadFileEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<DatapadFileEditorViewModel, Task<bool>> _submit;
    private DatapadFolderChoice? _parent;
    private decimal? _encryptionLevel = 0;

    /// <param name="version">The file version an edit is based on; <see langword="null"/> for a new file.</param>
    internal DatapadFileEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        DatapadLimits limits,
        IReadOnlyList<DatapadFolderChoice> parents,
        long? version,
        Func<Task<MediaChoice?>> chooseMedia,
        Func<Guid, MediaItem?> findMedia,
        Func<IReadOnlyCollection<Guid>, Task<bool>> loadPictures,
        Func<DatapadFileEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Limits = limits;
        Version = version;
        _submit = submit;
        BodyEditor = new ContentBodyEditor(Translate, limits.MaximumBodyLength, limits.MaximumMediaPerFile, chooseMedia, findMedia,
            loadPictures, HandleUnexpectedEditorFailure);
        foreach (var parent in parents)
        {
            Parents.Add(parent);
        }

        _parent = Parents.FirstOrDefault();
    }

    /// <summary>Chosen when the dialog opens and sent with every try of a new file.</summary>
    public Guid FileId { get; } = Guid.NewGuid();

    public long? Version { get; private set; }

    public bool IsEdit => Version is not null;

    public DatapadLimits Limits { get; }

    public static decimal MaximumLevel => DatapadLevels.Maximum;

    /// <summary>The file's text, toolbar, media and preview.</summary>
    public ContentBodyEditor BodyEditor { get; }

    public ObservableCollection<DatapadFolderChoice> Parents { get; } = [];

    public string FileTitleLabel => Translate("datapads.fileTitle");

    public string ParentLabel => Translate("datapads.parentFolder");

    public string EncryptionLevelLabel => Translate("datapads.encryptionLevel");

    public string EncryptionLevelHelp => Translate("datapads.encryptionLevelHelp");

    public DatapadFolderChoice? Parent
    {
        get => _parent;
        set
        {
            if (_parent == value)
            {
                return;
            }

            _parent = value;
            OnPropertyChanged();
        }
    }

    public decimal? EncryptionLevel
    {
        get => _encryptionLevel;
        set
        {
            if (_encryptionLevel == value)
            {
                return;
            }

            _encryptionLevel = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Selects the place <paramref name="folderId"/>, or the top of the datapad when it is not offered.</summary>
    public void PlaceIn(Guid? folderId) =>
        Parent = Parents.FirstOrDefault(choice => choice.FolderId == folderId) ?? Parents.FirstOrDefault();

    internal void BaseOn(long version) => Version = version;

    internal JsonElement CreateBody() =>
        IsEdit
            ? JsonSerializer.SerializeToElement(new
            {
                version = Version,
                parentFolderId = Parent?.FolderId,
                title = Name,
                body = BodyEditor.Body,
                encryptionLevel = (int)(EncryptionLevel ?? 0)
            }, JsonOptions)
            : JsonSerializer.SerializeToElement(new
            {
                fileId = FileId,
                parentFolderId = Parent?.FolderId,
                title = Name,
                body = BodyEditor.Body,
                encryptionLevel = (int)(EncryptionLevel ?? 0)
            }, JsonOptions);

    /// <summary>Lists every missing or wrong value at once, so one try shows all the fixes the file needs.</summary>
    private protected override async Task<bool> SubmitAsync()
    {
        await BodyEditor.FinishPressesAsync();
        string[] problems = [.. ProblemCodes().Select(code => Localizer.TranslateApiError(code, Locale))];
        ErrorMessage = problems.Length == 0 ? null : string.Join('\n', problems);
        return ErrorMessage is null && await _submit(this);
    }

    private IEnumerable<string> ProblemCodes()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return "errors.invalidDatapadFileTitle";
        }

        if (string.IsNullOrWhiteSpace(BodyEditor.Body))
        {
            yield return "errors.invalidDatapadFileBody";
        }

        if (!DatapadLevels.IsValid(EncryptionLevel))
        {
            yield return "errors.invalidEncryptionLevel";
        }
    }

    private void HandleUnexpectedEditorFailure(Exception exception)
    {
        Trace.TraceError("Unhandled datapad file editor exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }
}
