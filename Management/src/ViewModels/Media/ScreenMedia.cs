using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <summary>
/// The library media of a screen whose content places pictures and videos, shared by the News, Datapads and Messages
/// screens: the media the screen has seen with their downloaded pictures, previews of content, and the media library
/// dialog, where an upload records the screen's <paramref name="origin"/>.
/// </summary>
/// <param name="origin">The API name of the origin media uploaded from the screen records.</param>
internal sealed class ScreenMedia(
    IManagementApiClient apiClient,
    IManagementLocalizer localizer,
    IMediaDialogService dialogs,
    string apiBaseUrl,
    string origin)
{
    private readonly MediaCache _cache = new(apiClient, apiBaseUrl);

    public MediaItem? Find(Guid mediaId) => _cache.Find(mediaId);

    /// <summary>Remembers the media a content resource carries as sub-entities.</summary>
    public void Remember(SirenEntity content) => _cache.Remember((content.Entities ?? []).Select(MediaMappings.ToMediaItem));

    /// <inheritdoc cref="MediaCache.LoadPicturesAsync"/>
    public Task<bool> LoadPicturesAsync(IEnumerable<Guid> mediaIds, string locale) => _cache.LoadPicturesAsync(mediaIds, locale);

    /// <summary>The body as players will see it, with the pictures downloaded so far.</summary>
    public IReadOnlyList<ContentBlock> Preview(string body, Func<string, string> translate) =>
        new ContentPreviewBuilder(Find, translate).Build(body);

    /// <summary>Opens the media library to look at, upload, and remove media.</summary>
    public async Task BrowseAsync(string libraryHref, string locale) =>
        await ShowAsync(CreateLibrary(libraryHref, locale, isChoosing: false));

    /// <summary>Opens the media library to choose media for content.</summary>
    /// <returns>The chosen media; <see langword="null"/> when the dialog was closed without choosing.</returns>
    public async Task<MediaChoice?> ChooseAsync(string libraryHref, string locale)
    {
        var library = CreateLibrary(libraryHref, locale, isChoosing: true);
        await ShowAsync(library);
        return library.Chosen;
    }

    private async Task ShowAsync(MediaLibraryViewModel library)
    {
        await library.LoadAsync();
        await dialogs.ShowMediaLibraryAsync(library);
    }

    private MediaLibraryViewModel CreateLibrary(string libraryHref, string locale, bool isChoosing) =>
        new(apiClient, localizer, dialogs, _cache, apiBaseUrl, locale, libraryHref, origin, isChoosing);
}
