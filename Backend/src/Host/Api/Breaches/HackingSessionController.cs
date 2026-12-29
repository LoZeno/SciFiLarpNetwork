using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The hacking access of a network's sign-in screen (SPEC-68). The device and the network come from the device check, and
/// the character from the checked access code, or username and password.
/// </summary>
[ApiController]
[Route("api/v1/device")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
public sealed class HackingSessionController(
    IHackingSessionService hackingSessions,
    ICharacterSessionService characterSessions,
    IDeviceAccessService deviceAccess,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private BreachResources Resources => new(text, Request.PathBase);

    /// <summary>Its attempts share the limit of sign-in attempts.</summary>
    [HttpPost("networks/{networkId:guid}/hacking-access")]
    [RequireDeviceNetwork]
    [EnableRateLimiting(NetworkSignInRateLimit.PolicyName)]
    public async Task<ActionResult<SirenEntity<HackingSessionProperties>>> Start(
        Guid networkId,
        [FromBody] NetworkSignInRequest request,
        CancellationToken cancellationToken)
    {
        var access = HttpContext.Features.GetRequiredFeature<DeviceNetworkAccess>();
        var (deviceId, network) = (access.Device!.DeviceId, access.Network!);
        var result = request.UsesAccessCode
            ? await hackingSessions.StartWithAccessCodeAsync(
                deviceId, network.NetworkId, request.AccessCode, cancellationToken)
            : await hackingSessions.StartWithPasswordAsync(
                deviceId, network.NetworkId, request.UserName!, request.Password!, cancellationToken);
        CharacterSessionCookie.Clear(HttpContext);
        if (result.Session is not { } session)
        {
            HackingSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, result.Refusal switch
            {
                null => HackingPlugErrors.ToApiException(PlugUseRefusal.HackingNotAllowed),
                { } refusal when request.UsesAccessCode => NetworkSignInErrors.ToApiException(refusal),
                { } refusal => NetworkSignInErrors.ToPasswordApiException(refusal)
            });
        }

        HackingSessionCookie.Write(HttpContext, result.Token!, session.ExpiresAtUtc);
        return StatusCode(StatusCodes.Status201Created,
            Resources.Session(session, network, await ShowsLevelsAsync(cancellationToken)));
    }

    /// <summary>The open page also asks for this to keep in contact, so the session stays while the page is there.</summary>
    [HttpGet("hacking-session")]
    [RequireHackingSession]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<HackingSessionProperties>>> GetSession(CancellationToken cancellationToken)
    {
        var current = HttpContext.Features.GetRequiredFeature<CurrentHackingSession>();
        return Ok(Resources.Session(current.Session, current.Network, await ShowsLevelsAsync(cancellationToken)));
    }

    /// <summary><b>Leave</b>: ends every session of this device; succeeds when there is none.</summary>
    [HttpDelete("hacking-session")]
    public async Task<IActionResult> Leave(CancellationToken cancellationToken)
    {
        if (await deviceAccess.FindDeviceAsync(DeviceCookie.Read(Request), cancellationToken) is { } device)
        {
            DeviceCookie.Renew(HttpContext);
            await characterSessions.EndDeviceSessionsAsync(
                device.DeviceId, CharacterSessionEndReason.SignedOut, cancellationToken);
        }

        CharacterSessionCookie.Clear(HttpContext);
        HackingSessionCookie.Clear(HttpContext);
        return NoContent();
    }

    private async Task<bool> ShowsLevelsAsync(CancellationToken cancellationToken) =>
        (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers;
}
