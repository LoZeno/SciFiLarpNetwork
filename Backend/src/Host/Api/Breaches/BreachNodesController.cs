using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The inboxes and Storages of the breached network (WEBFORM-16). A protected one opens by a hacking challenge on the
/// target <c>inbox</c> or <c>storage</c>.
/// </summary>
[ApiController]
[Route("api/v1/device/breach/nodes")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachNodesController(
    IBreachNodeService nodes,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    /// <param name="search">A part of the address, in any case.</param>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachNodePageProperties>>> GetNodes(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var found = await nodes.GetPageAsync(Breach, search, page, cancellationToken);
        return Ok((await ResourcesAsync(cancellationToken)).Page(found, search));
    }

    /// <summary>Shows a node that is open in the breach. Any other is refused.</summary>
    [HttpGet("{nodeId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachNodeProperties>>> GetNode(Guid nodeId,
        CancellationToken cancellationToken) =>
        await AnswerAsync(await nodes.FindOpenAsync(Breach, nodeId, cancellationToken), cancellationToken);

    /// <summary>Opens a node without protection. Asking again changes nothing.</summary>
    [HttpPost("{nodeId:guid}/open")]
    public async Task<ActionResult<SirenEntity<BreachNodeProperties>>> Open(Guid nodeId,
        CancellationToken cancellationToken) =>
        await AnswerAsync(await nodes.OpenAsync(Breach, nodeId, cancellationToken), cancellationToken);

    private async Task<ActionResult<SirenEntity<BreachNodeProperties>>> AnswerAsync(BreachNodeResult result,
        CancellationToken cancellationToken) =>
        result.Node is { } node
            ? Ok((await ResourcesAsync(cancellationToken)).OpenNode(node))
            : DeviceErrorResults.Create(HttpContext, BreachErrors.ToApiException(result.Refusal!.Value));

    private async Task<BreachNodeResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(text, Request.PathBase, (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers);
}
