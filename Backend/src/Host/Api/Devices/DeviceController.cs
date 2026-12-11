using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SciFiLarpNetwork.Backend.Api.Networks;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// The player-facing view of this browser's registration: which device it is and which networks it may open. Every
/// request is checked against the device cookie; network identifiers from the client are never trusted.
/// </summary>
[ApiController]
[Route("api/v1/device")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
public sealed class DeviceController(
    IDeviceAccessService deviceAccess,
    INetworkService networkService,
    INetworkBackgroundImageService imageService,
    IApplicationText text) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<CurrentDeviceProperties>>> GetCurrentDevice(
        CancellationToken cancellationToken)
    {
        var device = await deviceAccess.FindDeviceAsync(DeviceCookie.Read(Request), cancellationToken);
        if (device is null)
        {
            DeviceCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, DeviceErrors.NotRegistered());
        }

        DeviceCookie.Renew(HttpContext);
        var networks = await networkService.GetNetworksAsync(includeDisabled: false, cancellationToken);
        return Ok(Resources.Current(device, networks));
    }

    [HttpGet("networks/{networkId:guid}")]
    [RequireDeviceNetwork]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<DeviceNetworkProperties>> OpenNetwork(Guid networkId) =>
        Ok(Resources.Network(OpenedNetwork));

    /// <summary>The opened network's uploaded background image; a network without one uses its theme's image.</summary>
    [HttpGet("networks/{networkId:guid}/background-image")]
    [RequireDeviceNetwork]
    public async Task<IActionResult> GetBackgroundImage(Guid networkId, CancellationToken cancellationToken)
    {
        var reference = OpenedNetwork.BackgroundImage
            ?? throw NetworkErrors.ToApiException(NetworkOutcome.NotFound);
        // The address names the network, not the image, so the browser revalidates each use; the image id is the
        // validator, so an unchanged image costs a 304 and no file read.
        var entityTag = new EntityTagHeaderValue($"\"{reference.ImageId:N}\"");
        Response.Headers.CacheControl = "private, no-cache";
        Response.GetTypedHeaders().ETag = entityTag;
        if (Request.GetTypedHeaders().IfNoneMatch.Any(tag => tag.Compare(entityTag, useStrongComparison: false)
                || tag.Equals(EntityTagHeaderValue.Any)))
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        var image = await imageService.GetImageAsync(reference.ImageId, cancellationToken)
            ?? throw NetworkErrors.ToApiException(NetworkOutcome.NotFound);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Content, image.MediaType);
    }

    private NetworkSummary OpenedNetwork => HttpContext.Features.GetRequiredFeature<DeviceNetworkAccess>().Network!;

    private DeviceResources Resources => new(text, Request.PathBase);
}
