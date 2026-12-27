using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// The hacking plugs of the game (SPEC-27). A plug's code is in the answer that makes it and nowhere else.
/// </summary>
[ApiController]
[Route("api/v1/hacking-plugs")]
[Produces(SirenMediaTypes.Json)]
public sealed class HackingPlugsController(IHackingPlugService plugs, IHackingPlugHistory history, IApplicationText text)
    : ControllerBase
{
    private HackingPlugResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<HackingPlugCollectionProperties>>> GetPlugs(
        [FromQuery] bool includeArchived,
        CancellationToken cancellationToken) =>
        Ok(Resources.Plugs(await plugs.GetPlugsAsync(includeArchived, cancellationToken), includeArchived));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{plugId:guid}")]
    public async Task<ActionResult<SirenEntity<PlugSummary>>> GetPlug(Guid plugId, CancellationToken cancellationToken) =>
        Ok(Resources.Plug(await plugs.GetPlugAsync(plugId, cancellationToken)
                          ?? throw HackingPlugErrors.ToApiException(PlugOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{plugId:guid}/uses")]
    public async Task<ActionResult<SirenEntity<HackingPlugUsesProperties>>> GetUses(
        Guid plugId,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default) =>
        Ok(Resources.Uses(plugId, await history.GetUsesAsync(plugId, page, cancellationToken)
                                  ?? throw HackingPlugErrors.ToApiException(PlugOutcome.NotFound)));

    /// <summary>
    /// Creates a plug and answers with its code. A repeated creation answers 200 without the code, which can no longer be
    /// read.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<PlugWithCode>>> CreatePlug(
        [FromBody] HackingPlugCreateRequest request,
        CancellationToken cancellationToken)
    {
        var plug = HackingPlugErrors.Unwrap(await plugs.CreatePlugAsync(
            request.PlugId,
            new PlugDefinition(
                request.Name,
                new PlugPower(request.Kind, request.Level, request.BoostLevels, request.CeilingDifficulty),
                request.UsageMode,
                request.RemainingUses),
            cancellationToken));
        return StatusCode(plug.Code is null ? StatusCodes.Status200OK : StatusCodes.Status201Created, Resources.PlugCode(plug));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{plugId:guid}")]
    public async Task<ActionResult<SirenEntity<PlugSummary>>> UpdatePlug(
        Guid plugId,
        [FromBody] HackingPlugUpdateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Plug(HackingPlugErrors.Unwrap(await plugs.UpdatePlugAsync(
            plugId,
            request.Version,
            new PlugDefinition(
                request.Name,
                new PlugPower(request.Kind, request.Level, request.BoostLevels, request.CeilingDifficulty),
                request.UsageMode,
                request.RemainingUses),
            cancellationToken))));

    /// <summary>Replaces the plug's code and answers with the new one.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{plugId:guid}/code")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<PlugWithCode>>> RegenerateCode(
        Guid plugId,
        [FromBody] HackingPlugCodeRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.PlugCode(HackingPlugErrors.Unwrap(
            await plugs.RegenerateCodeAsync(plugId, request.Version, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{plugId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<PlugSummary>>> ArchivePlug(Guid plugId, CancellationToken cancellationToken) =>
        Ok(Resources.Plug(HackingPlugErrors.Unwrap(await plugs.ArchivePlugAsync(plugId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{plugId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<PlugSummary>>> UnarchivePlug(Guid plugId, CancellationToken cancellationToken) =>
        Ok(Resources.Plug(HackingPlugErrors.Unwrap(await plugs.UnarchivePlugAsync(plugId, cancellationToken))));
}
