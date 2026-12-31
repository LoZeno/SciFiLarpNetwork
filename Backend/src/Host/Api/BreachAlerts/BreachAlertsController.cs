using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

/// <summary>
/// The signed-in character's alerts about breaches of the signed-in network (SPEC-70). An alert is tracked with a hacking
/// challenge against one of its targets.
/// </summary>
[ApiController]
[Route("api/v1/device/breach-alerts")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.AccessCybersecurity)]
public sealed class BreachAlertsController(IBreachAlertService alerts, IApplicationText text) : ControllerBase
{
    private Guid SessionId => HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session.SessionId;

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachAlertsProperties>>> GetAlerts(CancellationToken cancellationToken) =>
        Ok(new BreachAlertResources(text, Request.PathBase).Alerts(await alerts.ListAsync(SessionId, cancellationToken)));

    /// <summary>Makes the alerts that the player saw no longer new, on every device.</summary>
    [HttpPost("seen")]
    public async Task<IActionResult> MarkSeen([FromBody] BreachAlertsSeenRequest request, CancellationToken cancellationToken)
    {
        await alerts.MarkSeenAsync(SessionId, request.AlertIds, cancellationToken);
        return NoContent();
    }
}
