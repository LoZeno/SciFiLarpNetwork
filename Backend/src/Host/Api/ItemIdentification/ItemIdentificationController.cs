using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <summary>
/// Identifies the item on a scanned card, for every signed-in character (WEBFORM-19). The code travels in the body, so it
/// never appears in an address.
/// </summary>
[ApiController]
[Route("api/v1/device/item-identification")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class ItemIdentificationController(IItemIdentificationService items, IApplicationText text) : ControllerBase
{
    private ItemIdentificationResources Resources => new(text, Request.PathBase);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<ItemIdentificationProperties>> GetIdentification() => Ok(Resources.Identification());

    [HttpPost("identifications")]
    public async Task<ActionResult<SirenEntity<IdentifiedItemProperties>>> Identify(
        [FromBody] ItemIdentificationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await items.IdentifyAsync(request.Code, cancellationToken);
        return result.Item is { } item
            ? Ok(Resources.Identified(item))
            : DeviceErrorResults.Create(HttpContext, ItemIdentificationErrors.ToApiException(result.Outcome));
    }
}
