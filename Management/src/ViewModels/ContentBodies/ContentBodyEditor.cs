using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>
/// The Markdown text of a dialog that writes content players read, shared by news stories and datapad files: the text
/// exactly as typed, a formatting toolbar, media from the library, a count of the media against the limit, and a preview
/// as players will see it.
/// </summary>
public sealed class ContentBodyEditor : ObservableViewModel
{
    private readonly Func<string, string> _translate;
    private readonly Func<Task<MediaChoice?>> _chooseMedia;
    private readonly Func<IReadOnlyCollection<Guid>, Task<bool>> _loadPictures;
    private readonly ContentPreviewBuilder _previewBuilder;
    private readonly AsyncCommand _loadPreviewPicturesCommand;
    private readonly Action<Exception> _onFailure;
    private Task _lastPress = Task.CompletedTask;
    private string _body = string.Empty;
    private int _selectionStart;
    private int _selectionEnd;
    private IReadOnlyList<ContentBlock> _preview = [];

    /// <param name="translate">Translates a localization key into the dialog's language.</param>
    /// <param name="onFailure">Shows an unexpected failure of a toolbar command in the dialog.</param>
    public ContentBodyEditor(
        Func<string, string> translate,
        int maximumBodyLength,
        int maximumMedia,
        Func<Task<MediaChoice?>> chooseMedia,
        Func<Guid, MediaItem?> findMedia,
        Func<IReadOnlyCollection<Guid>, Task<bool>> loadPictures,
        Action<Exception> onFailure)
    {
        _translate = translate;
        _onFailure = onFailure;
        MaximumBodyLength = maximumBodyLength;
        MaximumMedia = maximumMedia;
        _chooseMedia = chooseMedia;
        _loadPictures = loadPictures;
        _previewBuilder = new ContentPreviewBuilder(findMedia, translate);
        BoldCommand = PressCommand(ToolbarButton.Bold);
        ItalicCommand = PressCommand(ToolbarButton.Italic);
        HeadingCommand = PressCommand(ToolbarButton.Heading);
        BulletedListCommand = PressCommand(ToolbarButton.BulletedList);
        NumberedListCommand = PressCommand(ToolbarButton.NumberedList);
        InsertMediaCommand = new AsyncCommand(InsertMediaAsync, onFailure);
        _loadPreviewPicturesCommand = new AsyncCommand(LoadPreviewPicturesAsync, onFailure);
    }

    public int MaximumBodyLength { get; }

    public int MaximumMedia { get; }

    public AsyncCommand BoldCommand { get; }

    public AsyncCommand ItalicCommand { get; }

    public AsyncCommand HeadingCommand { get; }

    public AsyncCommand BulletedListCommand { get; }

    public AsyncCommand NumberedListCommand { get; }

    public AsyncCommand InsertMediaCommand { get; }

    public IReadOnlyList<ContentBlock> Preview
    {
        get => _preview;
        private set
        {
            _preview = value;
            OnPropertyChanged();
        }
    }

    public string BodyLabel => _translate("news.body");

    public string PreviewLabel => _translate("news.preview");

    public string BoldLabel => _translate("news.bold");

    public string ItalicLabel => _translate("news.italic");

    public string HeadingLabel => _translate("news.heading");

    public string BulletedListLabel => _translate("news.bulletedList");

    public string NumberedListLabel => _translate("news.numberedList");

    public string InsertMediaLabel => _translate("media.insert");

    public string MediaCountText => string.Format(
        System.Globalization.CultureInfo.CurrentCulture,
        _translate("news.mediaCount"),
        ContentBodyMedia.Scan(Body).Embeds.Count,
        MaximumMedia);

    /// <summary>The Markdown text exactly as typed; it is sent unchanged, and the preview follows every change.</summary>
    public string Body
    {
        get => _body;
        set
        {
            if (_body == value)
            {
                return;
            }

            _body = value ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MediaCountText));
            RefreshPreview();
            _loadPreviewPicturesCommand.Execute(null);
        }
    }

    public int SelectionStart
    {
        get => _selectionStart;
        set
        {
            if (_selectionStart == value)
            {
                return;
            }

            _selectionStart = value;
            OnPropertyChanged();
        }
    }

    public int SelectionEnd
    {
        get => _selectionEnd;
        set
        {
            if (_selectionEnd == value)
            {
                return;
            }

            _selectionEnd = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Ends when every toolbar button pressed so far has changed the text, so that a save sends the change; a failed press
    /// has shown its own error.
    /// </summary>
    internal async Task FinishPressesAsync() =>
        await _lastPress.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);

    private AsyncCommand PressCommand(ToolbarButton button) => new(() => _lastPress = PressAsync(button), _onFailure);

    /// <summary>
    /// Presses the button away from the UI thread, since the library takes a few hundred milliseconds on the longest
    /// texts, then applies the result only if the text and its selection are still the ones it was given. A press waits for
    /// the one before it and works on its result.
    /// </summary>
    private async Task PressAsync(ToolbarButton button)
    {
        await FinishPressesAsync();
        var (body, start, end) = (Body, SelectionStart, SelectionEnd);
        var edit = await Task.Run(() => ContentBodyEdits.Press(button, body, start, end));
        if (Body == body && SelectionStart == start && SelectionEnd == end)
        {
            Apply(edit);
        }
    }

    private void Apply(ContentBodyEdit edit)
    {
        Body = edit.Text;
        SelectionStart = edit.SelectionStart;
        SelectionEnd = edit.SelectionEnd;
    }

    private async Task InsertMediaAsync()
    {
        if (await _chooseMedia() is { } choice)
        {
            Apply(ContentBodyEdits.InsertBlock(Body, SelectionStart, SelectionEnd, ContentBodyMedia.Write(choice.Embed)));
        }
    }

    private void RefreshPreview() => Preview = _previewBuilder.Build(Body);

    /// <summary>Downloads the pictures the preview shows without them, then draws the preview again.</summary>
    private async Task LoadPreviewPicturesAsync()
    {
        Guid[] missing = [.. Preview.OfType<ContentPreviewPicture>().Where(picture => picture.Content is null).Select(picture => picture.MediaId)];
        if (missing.Length > 0 && await _loadPictures(missing))
        {
            RefreshPreview();
        }
    }
}
