using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Registers this browser as a device with a one-time registration code, and shows a registered device its name and
/// networks. No administrator signs in here; the device is the one named by the device cookie, never one chosen by
/// the client.
/// </summary>
[ApiController]
[Route("api/v1/device/registration")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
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
    [EnableRateLimiting(DeviceRegistrationRateLimit.PolicyName)]
    public async Task<ActionResult<SirenEntity<DeviceRegistrationProperties>>> Register(
        [FromBody] DeviceRegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (await FindCurrentDeviceAsync(cancellationToken) is not null)
        {
            return DeviceErrorResults.Create(HttpContext, DeviceErrors.AlreadyRegistered());
        }

        var result = await registrations.RegisterAsync(request.Code, request.Name, cancellationToken);
        if (result.Value is not { } registration)
        {
            throw DeviceErrors.ToApiException(result.Outcome);
        }

        DeviceCookie.Write(HttpContext, registration.Secret);
        return StatusCode(StatusCodes.Status201Created,
            await RegistrationResourceAsync(registration.Device, cancellationToken));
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
