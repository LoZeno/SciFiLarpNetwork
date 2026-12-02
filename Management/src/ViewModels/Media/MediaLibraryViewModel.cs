using System.Collections.ObjectModel;
using System.Globalization;
using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Media;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <summary>
/// The media library dialog, shared by every screen that places media: every picture and video, filtered by origin, a
/// preview of the selected one, and, for administrators, upload and removal. An upload records the origin of the
/// screen that opened the dialog. The upload limits are always shown. When content is being written, the dialog also
/// lets the user choose the media to place, with its text and, for a video, its play settings.
/// </summary>
public sealed class MediaLibraryViewModel : ScreenViewModel
{
    private static readonly Dictionary<string, string> FormatNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/png"] = "PNG",
        ["image/jpeg"] = "JPEG",
        ["image/webp"] = "WebP",
        ["image/gif"] = "GIF",
        ["video/webm"] = "WebM",
        ["video/mp4"] = "MP4"
    };

    private readonly IMediaDialogService _dialogs;
    private readonly MediaCache _cache;
    private readonly string _mediaHref;
    private readonly string _origin;
    private readonly AsyncCommand _filterCommand;
    private readonly AsyncCommand _showSelectedCommand;
    private SirenEntity? _library;
    private MediaCollectionProperties? _limits;
    private MediaListItem? _selectedItem;
    private MediaOriginChoice? _selectedOrigin;
    private string _uploadName = string.Empty;
    private string _mediaText = string.Empty;
    private bool _autoplay;
    private bool _loop;
    private bool _controls = true;

    internal MediaLibraryViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IMediaDialogService dialogs,
        MediaCache cache,
        string apiBaseUrl,
        string locale,
        string mediaHref,
        string origin,
        bool isChoosing)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _cache = cache;
        _mediaHref = mediaHref;
        _origin = origin;
        IsChoosing = isChoosing;
        _filterCommand = new AsyncCommand(() => RunAsync(() => LoadLibraryAsync()), HandleUnexpectedFailure);
        _showSelectedCommand = new AsyncCommand(ShowSelectedAsync, HandleUnexpectedFailure);
        UploadCommand = new AsyncCommand(() => RunAsync(UploadAsync), HandleUnexpectedFailure,
            () => !IsBusy && _library?.FindAction("upload-media") is not null);
        RemoveCommand = new AsyncCommand(() => RunAsync(RemoveAsync), HandleUnexpectedFailure,
            () => !IsBusy && SelectedItem?.Media.RemoveAction is not null);
        ChooseCommand = new DelegateCommand(Choose, () => IsChoosing && SelectedItem is not null);
        CloseCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    /// <summary>Whether the dialog was opened to choose media for content.</summary>
    public bool IsChoosing { get; }

    /// <summary>The media chosen for the content; <see langword="null"/> until the user chooses.</summary>
    public MediaChoice? Chosen { get; private set; }

    public AsyncCommand UploadCommand { get; }

    public AsyncCommand RemoveCommand { get; }

    public DelegateCommand ChooseCommand { get; }

    public DelegateCommand CloseCommand { get; }

    public ObservableCollection<MediaListItem> Items { get; } = [];

    /// <summary><b>All</b> and each origin the library names.</summary>
    public ObservableCollection<MediaOriginChoice> OriginChoices { get; } = [];

    /// <summary>The origin the list is filtered by; changing it reloads the list.</summary>
    public MediaOriginChoice? SelectedOrigin
    {
        get => _selectedOrigin;
        set
        {
            if (_selectedOrigin == value)
            {
                return;
            }

            var reload = value is not null && _selectedOrigin is not null && value.Origin != _selectedOrigin.Origin;
            _selectedOrigin = value;
            OnPropertyChanged();
            if (reload)
            {
                _filterCommand.Execute(null);
            }
        }
    }

    public MediaListItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_selectedItem == value)
            {
                return;
            }

            _selectedItem = value;
            MediaText = value?.Media.Name ?? string.Empty;
            OnPropertyChanged();
            RefreshSelection();
            NotifyCommandsChanged();
            _showSelectedCommand.Execute(null);
        }
    }

    public string UploadName
    {
        get => _uploadName;
        set
        {
            if (_uploadName == value)
            {
                return;
            }

            _uploadName = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The text shown to people who cannot see the chosen media; it starts as the media's name.</summary>
    public string MediaText
    {
        get => _mediaText;
        set
        {
            if (_mediaText == value)
            {
                return;
            }

            _mediaText = value;
            OnPropertyChanged();
        }
    }

    public bool Autoplay
    {
        get => _autoplay;
        set => SetOption(ref _autoplay, value);
    }

    public bool Loop
    {
        get => _loop;
        set => SetOption(ref _loop, value);
    }

    public bool Controls
    {
        get => _controls;
        set => SetOption(ref _controls, value);
    }

    public bool HasSelection => SelectedItem is not null;

    public bool IsSelectedVideo => SelectedItem?.Media.IsVideo == true;

    public bool IsSelectedPicture => SelectedItem?.Media.IsPicture == true;

    /// <summary>The downloaded picture shown in the preview; <see langword="null"/> for a video or while loading.</summary>
    public byte[]? SelectedPicture => SelectedItem is { Media.IsPicture: true } item
        ? _cache.Find(item.Media.MediaId)?.PictureContent
        : null;

    public string SelectedDescription => SelectedItem?.DisplayName ?? string.Empty;

    public string LimitsText => _limits is { } limits
        ? string.Format(
            CultureInfo.CurrentCulture,
            Translate("media.limits"),
            FormatList(limits.PictureMediaTypes),
            MediaSizes.Format(limits.MaximumPictureByteCount),
            limits.MaximumPixelDimension,
            FormatList(limits.VideoMediaTypes),
            MediaSizes.Format(limits.MaximumVideoByteCount))
        : string.Empty;

    public int MaximumNameLength => _limits?.MaximumNameLength ?? 128;

    public string Title => Translate("media.library");

    public string OriginLabel => Translate("media.origin");

    public string UploadNameLabel => Translate("media.name");

    public string UploadLabel => Translate("media.upload");

    public string RemoveLabel => Translate("media.remove");

    public string ChooseLabel => Translate("media.insert");

    public string CloseLabel => Translate("common.close");

    public string MediaTextLabel => Translate("media.text");

    public string AutoplayLabel => Translate("media.autoplay");

    public string LoopLabel => Translate("media.loop");

    public string ControlsLabel => Translate("media.controls");

    public string AutoplayNote => Translate("media.autoplayMuted");

    public string VideoNote => Translate("media.videoNotPlayed");

    public string? Placeholder => _library is not null && Items.Count == 0 ? Translate("media.none") : null;

    public bool HasPlaceholder => Placeholder is not null;

    public override Task LoadAsync() => RunAsync(() => LoadLibraryAsync());

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(Title), nameof(UploadNameLabel), nameof(UploadLabel), nameof(RemoveLabel), nameof(ChooseLabel),
                     nameof(CloseLabel), nameof(MediaTextLabel), nameof(AutoplayLabel), nameof(LoopLabel),
                     nameof(ControlsLabel), nameof(AutoplayNote), nameof(VideoNote), nameof(LimitsText), nameof(Placeholder),
                     nameof(OriginLabel)
                 })
        {
            OnPropertyChanged(name);
        }

        RefreshOriginChoices();
    }

    private protected override void NotifyCommandsChanged()
    {
        UploadCommand.NotifyCanExecuteChanged();
        RemoveCommand.NotifyCanExecuteChanged();
        ChooseCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadLibraryAsync(Guid? select = null)
    {
        _library = await GetAsync(FilteredHref());
        _limits = SirenProperties.Read<MediaCollectionProperties>(_library.Properties);
        RefreshOriginChoices();
        IsLoaded = true;
        CanWrite = _library.FindAction("upload-media") is not null;
        var media = (_library.Entities ?? []).Select(MediaMappings.ToMediaItem).ToArray();
        _cache.Remember(media);
        var selectedId = select ?? SelectedItem?.Media.MediaId;
        ReplaceAll(Items, media.Select(item => new MediaListItem(item, Describe(item))));
        SelectedItem = Items.FirstOrDefault(item => item.Media.MediaId == selectedId);
        foreach (var name in new[] { nameof(LimitsText), nameof(MaximumNameLength), nameof(Placeholder), nameof(HasPlaceholder) })
        {
            OnPropertyChanged(name);
        }

        NotifyCommandsChanged();
    }

    private string FilteredHref() =>
        SelectedOrigin?.Origin is { } origin
            ? (_library?.FindAction("filter-media") ?? throw MissingAction())
                .ToQueryHref(new Dictionary<string, string?> { ["origin"] = origin })
            : _mediaHref;

    /// <summary>Lists <b>All</b> and each origin of the library in the current language, keeping the selected one.</summary>
    private void RefreshOriginChoices()
    {
        if (_limits is not { } limits)
        {
            return;
        }

        var selected = SelectedOrigin?.Origin;
        _selectedOrigin = null;
        ReplaceAll(OriginChoices,
            [new MediaOriginChoice(null, Translate("media.allOrigins")), .. limits.Origins.Select(origin => new MediaOriginChoice(origin, OriginName(origin)))]);
        _selectedOrigin = OriginChoices.FirstOrDefault(choice => choice.Origin == selected) ?? OriginChoices[0];
        OnPropertyChanged(nameof(SelectedOrigin));
    }

    private string OriginName(string origin) => Translate($"media.origins.{origin}");

    private async Task ShowSelectedAsync()
    {
        if (SelectedItem is { Media.IsPicture: true } item && await _cache.LoadPicturesAsync([item.Media.MediaId], Locale))
        {
            OnPropertyChanged(nameof(SelectedPicture));
        }
    }

    /// <summary>
    /// Asks for a file and uploads it under the typed name, or the file's own name without its extension. A file
    /// larger than the largest video is refused before it is sent.
    /// </summary>
    private async Task UploadAsync()
    {
        var action = _library?.FindAction("upload-media") ?? throw MissingAction();
        var limits = _limits ?? throw MissingAction();
        if (await _dialogs.PickMediaFileAsync(limits.MaximumVideoByteCount) is not { } file)
        {
            return;
        }

        if (file.Content.LongLength > limits.MaximumVideoByteCount)
        {
            StatusMessage = Translate("errors.mediaTooLarge");
            return;
        }

        var name = string.IsNullOrWhiteSpace(UploadName) ? Path.GetFileNameWithoutExtension(file.FileName) : UploadName;
        var uploaded = await ApiClient.UploadFileActionAsync(
            ApiBaseUrl,
            action,
            new Dictionary<string, string> { ["name"] = name, ["origin"] = _origin },
            new UploadFile("file", file.FileName, file.Content),
            Locale);
        UploadName = string.Empty;
        await LoadLibraryAsync(MediaMappings.ToMediaItem(uploaded).MediaId);
        StatusMessage = Translate("actions.completed");
    }

    private async Task RemoveAsync()
    {
        if (SelectedItem is not { Media.RemoveAction: { } action } item)
        {
            throw MissingAction();
        }

        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("media.remove"),
            string.Format(CultureInfo.CurrentCulture, Translate("media.removeConfirm"), item.Media.Name),
            Translate("media.remove"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        await ApiClient.ExecuteActionAsync(ApiBaseUrl, action, Locale);
        SelectedItem = null;
        await LoadLibraryAsync();
        StatusMessage = Translate("actions.completed");
    }

    private void Choose()
    {
        if (SelectedItem is not { } item)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(MediaText))
        {
            StatusMessage = Translate("errors.missingMediaText");
            return;
        }

        var options = item.Media.IsVideo
            ? (Autoplay ? ContentVideoOptions.Autoplay : ContentVideoOptions.None) |
              (Loop ? ContentVideoOptions.Loop : ContentVideoOptions.None) |
              (Controls ? ContentVideoOptions.Controls : ContentVideoOptions.None)
            : ContentVideoOptions.None;
        Chosen = new MediaChoice(_cache.Find(item.Media.MediaId) ?? item.Media,
            new ContentMediaEmbed(item.Media.MediaId, MediaText.Trim(), options));
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void SetOption(ref bool option, bool value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (option == value)
        {
            return;
        }

        option = value;
        OnPropertyChanged(name);
    }

    private void RefreshSelection()
    {
        foreach (var name in new[]
                 {
                     nameof(HasSelection), nameof(IsSelectedVideo), nameof(IsSelectedPicture), nameof(SelectedPicture),
                     nameof(SelectedDescription)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private string Describe(MediaItem media)
    {
        var kind = Translate(media.IsVideo ? "media.video" : "media.picture");
        var size = media is { Width: { } width, Height: { } height }
            ? $"{MediaSizes.Format(media.ByteCount)} · {width} × {height}"
            : MediaSizes.Format(media.ByteCount);
        return $"{media.Name} · {OriginName(media.Origin)} · {kind} · {FormatName(media.MediaType)} · {size}";
    }

    private static string FormatList(IEnumerable<string> mediaTypes) => string.Join(", ", mediaTypes.Select(FormatName));

    private static string FormatName(string mediaType) => FormatNames.GetValueOrDefault(mediaType, mediaType);
}
