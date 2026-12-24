using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <summary>
/// Substance pictures for a signed-in character, by the player media access rule (WEBFORM-08): there is no list, and
/// players learn an identifier only with a substance they identified.
/// </summary>
[ApiController]
[Route("api/v1/device/substance-images")]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class PlayerSubstanceImagesController(ISubstanceImageService images) : ControllerBase
{
    /// <summary>An identifier always names the same bytes, so responses may be cached for long.</summary>
    [HttpGet("{imageId:guid}")]
    public async Task<IActionResult> GetImage(Guid imageId, CancellationToken cancellationToken)
    {
        if (await images.GetImageAsync(imageId, cancellationToken) is not { } image)
        {
            return DeviceErrorResults.Create(HttpContext, SubstanceErrors.ToApiException(SubstanceOutcome.NotFound));
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(image.Content, image.MediaType);
    }
}
