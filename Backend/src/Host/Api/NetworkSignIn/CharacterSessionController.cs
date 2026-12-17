using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Signs characters in to the networks of this registered device, and shows and ends the device's character session
/// (SPEC-43). The device and the network come from the device cookie and the device check; the character comes from
/// the checked access code, or username and password (SPEC-45). No identifier sent by the client is trusted on its own.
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
        var (deviceId, network) = (access.Device!.DeviceId, access.Network!);
        var result = request.UsesAccessCode
            ? await signIn.SignInWithAccessCodeAsync(
                deviceId, network.NetworkId, request.AccessCode, cancellationToken)
            : await signIn.SignInWithPasswordAsync(
                deviceId, network.NetworkId, request.UserName!, request.Password!, cancellationToken);
        if (result.Refusal is { } refusal)
        {
            CharacterSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, request.UsesAccessCode
                ? NetworkSignInErrors.ToApiException(refusal)
                : NetworkSignInErrors.ToPasswordApiException(refusal));
        }

        CharacterSessionCookie.Write(HttpContext, result.Token!, result.Session!.ExpiresAtUtc);
        return StatusCode(StatusCodes.Status201Created, Resource(result.Session, network));
    }

    [HttpGet("character-session")]
    [RequireCharacterSession]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<CharacterSessionProperties>> GetSession()
    {
        var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
        return Ok(Resource(current.Session, current.Network));
    }

    /// <summary>Ends every character session of this device; succeeds when there is none.</summary>
    [HttpDelete("character-session")]
    public async Task<IActionResult> EndSessions(CancellationToken cancellationToken)
    {
        if (await deviceAccess.FindDeviceAsync(DeviceCookie.Read(Request), cancellationToken) is { } device)
        {
            DeviceCookie.Renew(HttpContext);
            await characterSessions.EndDeviceSessionsAsync(
                device.DeviceId, CharacterSessionEndReason.SignedOut, cancellationToken);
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
            Properties = new CharacterSessionProperties(session.SessionId, session.Title, session.Name, network.NetworkId,
                network.Code, session.GameDay, session.ExpiresAtUtc),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = resources.CharacterSessionPath },
                new SirenLink { Rel = [SirenRelations.Network], Href = resources.NetworkPath(network.NetworkId) },
                new SirenLink { Rel = [SirenRelations.Device], Href = resources.DevicePath }
            ],
            Actions = [resources.EndCharacterSessionAction()]
        };
    }
}
