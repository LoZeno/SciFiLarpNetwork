using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Signs characters in to the networks of this registered device, and shows and ends the device's character session
/// (SPEC-43). The device and the network come from the device cookie and the device check; the character comes from
/// the checked access code. No identifier sent by the client is trusted on its own.
/// </summary>
[ApiController]
[Route("api/v1/device")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
public sealed class CharacterSessionController(
    INetworkSignInService signIn,
    ICharacterSessionService characterSessions,
    IDeviceAccessService deviceAccess,
    IApplicationText text) : ControllerBase
{
    [HttpPost("networks/{networkId:guid}/sign-in")]
    [RequireDeviceNetwork]
    [EnableRateLimiting(NetworkSignInRateLimit.PolicyName)]
    public async Task<ActionResult<SirenEntity<CharacterSessionProperties>>> SignIn(
        Guid networkId,
        [FromBody] NetworkSignInRequest request,
        CancellationToken cancellationToken)
    {
        var access = HttpContext.Features.GetRequiredFeature<DeviceNetworkAccess>();
        var result = await signIn.SignInWithAccessCodeAsync(
            access.Device!.DeviceId, access.Network!.NetworkId, request.AccessCode, cancellationToken);
        if (result.Refusal is { } refusal)
        {
            CharacterSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, NetworkSignInErrors.ToApiException(refusal));
        }

        CharacterSessionCookie.Write(HttpContext, result.Token!, result.Session!.ExpiresAtUtc);
        return StatusCode(StatusCodes.Status201Created, Resource(result.Session, access.Network));
    }

    [HttpGet("character-session")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<CharacterSessionProperties>>> GetSession(
        CancellationToken cancellationToken)
    {
        var secret = DeviceCookie.Read(Request);
        var device = await deviceAccess.FindDeviceAsync(secret, cancellationToken);
        if (device is null)
        {
            DeviceCookie.Clear(HttpContext);
            CharacterSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, DeviceErrors.NotRegistered());
        }

        DeviceCookie.Renew(HttpContext);
        var session = await characterSessions.FindAsync(
            CharacterSessionCookie.Read(Request), device.DeviceId, cancellationToken);
        var access = session is null
            ? null
            : await deviceAccess.OpenNetworkAsync(secret, session.NetworkId, cancellationToken);
        if (session is null || access is not { Status: DeviceNetworkStatus.Allowed, Network: { } network })
        {
            CharacterSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, NetworkSignInErrors.Ended());
        }

        return Ok(Resource(session, network));
    }

    /// <summary>Ends every character session of this device; succeeds when there is none.</summary>
    [HttpDelete("character-session")]
    public async Task<IActionResult> EndSessions(CancellationToken cancellationToken)
    {
        if (await deviceAccess.FindDeviceAsync(DeviceCookie.Read(Request), cancellationToken) is { } device)
        {
            DeviceCookie.Renew(HttpContext);
            await characterSessions.EndDeviceSessionsAsync(device.DeviceId, cancellationToken);
        }
        else
        {
            DeviceCookie.Clear(HttpContext);
        }

        CharacterSessionCookie.Clear(HttpContext);
        return NoContent();
    }

    private SirenEntity<CharacterSessionProperties> Resource(CharacterSession session, NetworkSummary network)
    {
        var resources = new DeviceResources(text, Request.PathBase);
        return new SirenEntity<CharacterSessionProperties>
        {
            Class = ["character-session"],
            Properties = new CharacterSessionProperties(session.Title, session.Name, network.NetworkId, network.Code,
                session.GameDay, session.ExpiresAtUtc),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = resources.CharacterSessionPath },
                new SirenLink { Rel = [SirenRelations.Network], Href = resources.NetworkPath(network.NetworkId) },
                new SirenLink { Rel = [SirenRelations.Device], Href = resources.DevicePath }
            ]
        };
    }
}
