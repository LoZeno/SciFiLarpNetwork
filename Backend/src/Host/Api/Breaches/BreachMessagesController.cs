using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The messages of an open inbox of the breached network (WEBFORM-12). A locked one opens by a hacking challenge on the
/// target <c>message</c>.
/// </summary>
[ApiController]
[Route("api/v1/device/breach/nodes/{nodeId:guid}/messages")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachMessagesController(
    IBreachInboxService inboxes,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    /// <summary>The messages the inbox received, those its owner hid included.</summary>
    [HttpGet("inbox")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult<SirenEntity<BreachMessagePageProperties>>> GetInbox(Guid nodeId, [FromQuery] int page = 1,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(nodeId, MailboxView.Inbox, page, cancellationToken);

    /// <summary>The messages the inbox sent, those its owner hid included.</summary>
    [HttpGet("sent")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult<SirenEntity<BreachMessagePageProperties>>> GetSent(Guid nodeId, [FromQuery] int page = 1,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(nodeId, MailboxView.Sent, page, cancellationToken);

    /// <summary>
    /// Reads an open message. It is a command because the first reading goes to the hacking log. Its owner sees no sign of it.
    /// </summary>
    [HttpPost("{placeId:guid}/open")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<OpenBreachMessageProperties>>> OpenMessage(Guid nodeId, Guid placeId,
        CancellationToken cancellationToken)
    {
        var result = await inboxes.OpenMessageAsync(Breach, nodeId, placeId, cancellationToken);
        return result.Value is { } message
            ? Ok((await ResourcesAsync(cancellationToken)).OpenMessage(message))
            : Refused(result.Refusal!.Value);
    }

    /// <summary>Records that the text of a message was shown decoding.</summary>
    [HttpPost("{placeId:guid}/decoding")]
    public async Task<IActionResult> MarkDecoded(Guid nodeId, Guid placeId, CancellationToken cancellationToken) =>
        await inboxes.MarkDecodedAsync(Breach, nodeId, placeId, cancellationToken) is { } refusal
            ? Refused(refusal)
            : NoContent();

    private async Task<ActionResult<SirenEntity<BreachMessagePageProperties>>> GetPageAsync(Guid nodeId, MailboxView view,
        int page, CancellationToken cancellationToken)
    {
        var result = await inboxes.GetPageAsync(Breach, nodeId, view, page, cancellationToken);
        return result.Value is { } found
            ? Ok((await ResourcesAsync(cancellationToken)).Page(found))
            : Refused(result.Refusal!.Value);
    }

    private ObjectResult Refused(BreachNodeRefusal refusal) =>
        DeviceErrorResults.Create(HttpContext, BreachErrors.ToApiException(refusal));

    private async Task<BreachMessageResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(text, Request.PathBase, (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers);
}
