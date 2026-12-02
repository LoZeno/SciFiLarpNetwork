using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Media;

[ApiController]
[Route("api/v1/media")]
public sealed class MediaController(IMediaLibraryService media, IApplicationText text) : ControllerBase
{
    /// <summary>Lists the library, newest upload first; <paramref name="origin"/> keeps the media uploaded from it.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    [Produces(SirenMediaTypes.Json)]
    public async Task<ActionResult<SirenEntity<MediaCollectionProperties>>> GetMedia(
        [FromQuery] string? origin,
        CancellationToken cancellationToken)
    {
        MediaOrigin? filter = origin is null ? null : ParseOrigin(origin);
        return Ok(Resources.MediaCollection(await media.GetMediaAsync(filter, cancellationToken), filter));
    }

    /// <summary>
    /// Uploads a picture or video as <c>multipart/form-data</c> with a <c>name</c>, the <c>origin</c> it is uploaded
    /// from, and a <c>file</c>.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    [Produces(SirenMediaTypes.Json)]
    [RequestSizeLimit(MediaLimits.MaximumUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MediaLimits.MaximumUploadRequestBytes)]
    public async Task<ActionResult<SirenEntity<MediaSummary>>> UploadMedia(
        [FromForm] string? name,
        [FromForm] string? origin,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var uploadOrigin = ParseOrigin(origin);
        await using var content = file.OpenReadStream();
        var uploaded = MediaErrors.Unwrap(await media.UploadMediaAsync(name, uploadOrigin, content, cancellationToken));
        return StatusCode(StatusCodes.Status201Created, Resources.MediaItem(uploaded));
    }

    /// <summary>Removes media that no feature's current content uses.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{mediaId:guid}")]
    [Produces(SirenMediaTypes.Json)]
    public async Task<IActionResult> RemoveMedia(Guid mediaId, CancellationToken cancellationToken)
    {
        var outcome = await media.RemoveMediaAsync(mediaId, cancellationToken);
        return outcome == MediaOutcome.Succeeded ? NoContent() : throw MediaErrors.ToApiException(outcome);
    }

    /// <summary>
    /// Serves the stored file with its stored type and supports range requests, so a video can jump ahead. An
    /// identifier always names the same bytes, so responses may be cached for long.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{mediaId:guid}/content")]
    public async Task<IActionResult> GetContent(Guid mediaId, CancellationToken cancellationToken)
    {
        var stored = await media.OpenMediaAsync(mediaId, cancellationToken)
            ?? throw MediaErrors.ToApiException(MediaOutcome.NotFound);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(stored.Content, stored.MediaType, enableRangeProcessing: true);
    }

    private static MediaOrigin ParseOrigin(string? origin) =>
        MediaOrigins.TryParse(origin, out var parsed)
            ? parsed
            : throw MediaErrors.ToApiException(MediaOutcome.InvalidOrigin);

    private MediaResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
