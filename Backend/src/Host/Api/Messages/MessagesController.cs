using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Messages;

[ApiController]
[Route("api/v1/messages")]
[Produces(SirenMediaTypes.Json)]
public sealed class MessagesController(IMessageService messages, IApplicationText text) : ControllerBase
{
    /// <summary>
    /// Lists messages without their bodies, newest first. <paramref name="characterId"/> and <paramref name="inboxId"/>
    /// keep the messages that reached that character or inbox; <paramref name="undelivered"/> keeps those with a
    /// recipient they did not reach.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<MessageCollectionProperties>>> GetMessages(
        [FromQuery] Guid? characterId,
        [FromQuery] Guid? inboxId,
        [FromQuery] bool undelivered = false,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var query = new MessageQuery(characterId, inboxId, undelivered, page);
        return Ok(Resources.MessageCollection(await messages.GetMessagesAsync(query, cancellationToken), query));
    }

    /// <summary>Returns the message with its body; every opening is recorded with the signed-in account.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{messageId:guid}")]
    public async Task<ActionResult<SirenEntity<MessageDetails>>> GetMessage(Guid messageId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(Resources.Message(MessageErrors.Unwrap(await messages.OpenMessageAsync(messageId, cancellationToken))));
    }

    /// <summary>Tells which chosen inboxes a message sent now would not reach, and why; it sends nothing.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("delivery-check")]
    public async Task<ActionResult<SirenEntity<DeliveryReport>>> CheckDelivery(
        [FromBody] DeliveryCheckRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.DeliveryReport(MessageErrors.Unwrap(await messages.CheckDeliveryAsync(request.ToCheck(), cancellationToken))));

    /// <summary>
    /// Sends a message or a reply. Recipients it cannot reach are marked as not delivered; the others still get it. A
    /// repeated submission returns the message already sent.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<MessageDetails>>> SendMessage(
        [FromBody] MessageSendRequest request,
        CancellationToken cancellationToken)
    {
        var sent = MessageErrors.Unwrap(await messages.SendMessageAsync(request.ToDraft(), cancellationToken));
        return StatusCode(StatusCodes.Status201Created, Resources.Message(sent));
    }

    private MessageResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
