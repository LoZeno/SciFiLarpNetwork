using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Api.Media;

/// <summary>
/// Player media access (WEBFORM-08): the content of a library picture or video, for a signed-in character. Players get
/// no list or search; they learn identifiers only inside content they may read.
/// </summary>
[ApiController]
[Route("api/v1/device/media")]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class PlayerMediaController(IMediaLibraryService media) : ControllerBase
{
    /// <summary>
    /// Serves the stored file with its stored type and supports range requests, so a video can jump ahead. An
    /// identifier always names the same bytes, so responses may be cached for long.
    /// </summary>
    [HttpGet("{mediaId:guid}/content")]
    public async Task<IActionResult> GetContent(Guid mediaId, CancellationToken cancellationToken)
    {
        if (await media.OpenMediaAsync(mediaId, cancellationToken) is not { } stored)
        {
            return DeviceErrorResults.Create(HttpContext, MediaErrors.ToApiException(MediaOutcome.NotFound));
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(stored.Content, stored.MediaType, enableRangeProcessing: true);
    }
}
