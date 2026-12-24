using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <summary>
/// Item pictures for a signed-in character, by the player media access rule (WEBFORM-08): there is no list, and players
/// learn an identifier only with an item they identified.
/// </summary>
[ApiController]
[Route("api/v1/device/item-images")]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class PlayerItemImagesController(IItemImageService images) : ControllerBase
{
    /// <summary>An identifier always names the same bytes, so responses may be cached for long.</summary>
    [HttpGet("{imageId:guid}")]
    public async Task<IActionResult> GetImage(Guid imageId, CancellationToken cancellationToken)
    {
        if (await images.GetImageAsync(imageId, cancellationToken) is not { } image)
        {
            return DeviceErrorResults.Create(HttpContext, ItemErrors.ToApiException(ItemOutcome.NotFound));
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(image.Content, image.MediaType);
    }
}
