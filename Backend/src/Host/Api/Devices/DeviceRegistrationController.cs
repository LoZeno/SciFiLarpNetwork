using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Registers this browser as a device, or changes its networks. Only administrators may; the device is the one named
/// by the device cookie, never one chosen by the client.
/// </summary>
[ApiController]
[Route("api/v1/device/registration")]
[Produces(SirenMediaTypes.Json)]
[Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
public sealed class DeviceRegistrationController(
    IDeviceRegistrationService registrations,
    IDeviceAccessService deviceAccess,
    INetworkService networkService,
    IApplicationText text) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<DeviceRegistrationProperties>>> GetRegistration(
        CancellationToken cancellationToken)
    {
        var device = await FindCurrentDeviceAsync(cancellationToken);
        return Ok(await RegistrationResourceAsync(device, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<SirenEntity<DeviceRegistrationProperties>>> Register(
        [FromBody] DeviceRegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (await FindCurrentDeviceAsync(cancellationToken) is not null)
        {
            throw DeviceErrors.AlreadyRegistered();
        }

        var result = await registrations.RegisterAsync(request.Name, request.NetworkIds, cancellationToken);
        if (result.Value is not { } registration)
        {
            throw DeviceErrors.ToApiException(result.Outcome);
        }

        DeviceCookie.Write(HttpContext, registration.Secret);
        return StatusCode(StatusCodes.Status201Created,
            await RegistrationResourceAsync(registration.Device, cancellationToken));
    }

    [HttpPut]
    public async Task<ActionResult<SirenEntity<DeviceRegistrationProperties>>> ChangeNetworks(
        [FromBody] DeviceNetworksRequest request,
        CancellationToken cancellationToken)
    {
        if (await FindCurrentDeviceAsync(cancellationToken) is not { } device)
        {
            return DeviceErrorResults.Create(HttpContext, DeviceErrors.RegistrationRemoved());
        }

        var result = await registrations.ChangeNetworksAsync(device.DeviceId, request.Version, request.NetworkIds,
            cancellationToken);
        if (result.Value is not { } changed)
        {
            throw DeviceErrors.ToApiException(result.Outcome);
        }

        return Ok(await RegistrationResourceAsync(changed, cancellationToken));
    }

    private async Task<DeviceSummary?> FindCurrentDeviceAsync(CancellationToken cancellationToken)
    {
        var device = await deviceAccess.FindDeviceAsync(DeviceCookie.Read(Request), cancellationToken);
        if (device is null)
        {
            DeviceCookie.Clear(HttpContext);
        }
        else
        {
            DeviceCookie.Renew(HttpContext);
        }

        return device;
    }

    private async Task<SirenEntity<DeviceRegistrationProperties>> RegistrationResourceAsync(
        DeviceSummary? device,
        CancellationToken cancellationToken) =>
        new DeviceResources(text, Request.PathBase).Registration(
            device,
            await networkService.GetNetworksAsync(includeDisabled: false, cancellationToken));
}
