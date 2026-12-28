using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <summary>What happened around hacking (SPEC-65), for readers and administrators. It is read-only.</summary>
[ApiController]
[Route("api/v1/hacking-log")]
[Produces(SirenMediaTypes.Json)]
public sealed class HackingLogController(IHackingLogService log, IApplicationText text) : ControllerBase
{
    /// <summary>Lists the entries that match every given filter, newest first.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<HackingLogProperties>>> GetEntries(
        [FromQuery] HackingLogFilter filter,
        CancellationToken cancellationToken)
    {
        var query = filter.ToQuery();
        return Ok(new HackingLogResources(text, Request.PathBase)
            .Entries(await log.GetEntriesAsync(query, cancellationToken), query));
    }
}
