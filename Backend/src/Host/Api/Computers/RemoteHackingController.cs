using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>
/// <b>Remote hacking</b> on the Computer screen (SPEC-50). The challenge of a network is started and played like every other
/// one, and the breached network has the same addresses as one breached from its own sign-in screen.
/// </summary>
[ApiController]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.AccessHacking)]
public sealed class RemoteHackingController(
    INetworkBridgeService bridges,
    IHackingSessionService hackingSessions,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    internal const string NetworksRoute = "/api/v1/device/computer/remote-networks";

    private CurrentCharacterSession Current => HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();

    [HttpGet(NetworksRoute)]
    [RequireGameFlag(GameFlag.GivesRemoteHacking)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<RemoteNetworksProperties>>> GetNetworks(CancellationToken cancellationToken)
    {
        var reachable = await bridges.GetReachableAsync(Current.Network.NetworkId, cancellationToken);
        var open = await hackingSessions.FindRemoteAsync(Current.Session.SessionId, isContact: false, cancellationToken);
        var settings = await hackingSettings.GetAsync(cancellationToken);
        return Ok(new ComputerResources(text, Request.PathBase)
            .RemoteNetworks(reachable, open?.Network, settings.Values.ShowLevelsToHackers));
    }
}
