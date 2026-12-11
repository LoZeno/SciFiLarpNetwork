using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>Lists registered devices for the Management application, changes their networks and unregisters them.</summary>
[ApiController]
[Route("api/v1/devices")]
[Produces(SirenMediaTypes.Json)]
public sealed class DevicesController(
    IDeviceListService deviceList,
    IDeviceRegistrationService registrations,
    INetworkService networkService,
    IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<DeviceCollectionProperties>>> GetDevices(
        CancellationToken cancellationToken)
    {
        var devices = await deviceList.GetDevicesAsync(cancellationToken);
        return Ok((await ResourcesAsync(cancellationToken)).DeviceCollection(devices));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{deviceId:guid}/networks")]
    public async Task<IActionResult> ChangeNetworks(
        Guid deviceId,
        [FromBody] DeviceNetworksRequest request,
        CancellationToken cancellationToken)
    {
        var result = await registrations.ChangeNetworksAsync(deviceId, request.Version, request.NetworkIds,
            cancellationToken);
        return result.Outcome == DeviceOutcome.Succeeded ? NoContent() : throw DeviceErrors.ToApiException(result.Outcome);
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{deviceId:guid}")]
    public async Task<IActionResult> Unregister(Guid deviceId, CancellationToken cancellationToken)
    {
        var outcome = await registrations.UnregisterAsync(deviceId, cancellationToken);
        return outcome == DeviceOutcome.Succeeded ? NoContent() : throw DeviceErrors.ToApiException(outcome);
    }

    private async Task<DeviceAdministrationResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(
            text,
            Request.PathBase,
            User.IsInRole(AdministratorRoles.Administrator),
            await networkService.GetNetworksAsync(includeDisabled: true, cancellationToken));
}
