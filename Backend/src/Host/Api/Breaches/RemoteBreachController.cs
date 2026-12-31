using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The end of a breach through a bridge (SPEC-50). It needs no skill, because a hacker who lost theirs during the breach
/// can still leave.
/// </summary>
[ApiController]
[AllowAnonymous]
[RequireCharacterSession]
[Route(Route)]
public sealed class RemoteBreachController(IHackingSessionService hackingSessions) : ControllerBase
{
    internal const string Route = "/api/v1/device/remote-breach";

    /// <summary><b>Leave</b>: ends the remote breach only, and succeeds when there is none.</summary>
    [HttpDelete]
    public async Task<IActionResult> Leave(CancellationToken cancellationToken)
    {
        var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
        await hackingSessions.LeaveRemoteAsync(current.Session.SessionId, cancellationToken);
        return NoContent();
    }
}
