using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>
/// The mailbox of the signed-in character's inbox on the signed-in network (WEBFORM-33). The character and the network
/// come from the character session only. No answer tells whether an address exists or was reached.
/// </summary>
[ApiController]
[Route("api/v1/device/mailbox")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class MailboxController(IPlayerMessageService messages) : ControllerBase
{
    private MailboxResources Resources => new(Request.PathBase);

    private MessageOwner Owner
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new MessageOwner(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpPost("sent")]
    public async Task<ActionResult<SirenEntity<SentMessageProperties>>> SendMessage(
        [FromBody] PlayerMessageSendRequest request,
        CancellationToken cancellationToken)
    {
        var result = await messages.SendMessageAsync(Owner, request.RequestId, request.ToDraft(), cancellationToken);
        return result.Value is { } receipt
            ? Created(Resources.SentMessagePath(receipt.MessageId), Resources.Sent(receipt))
            : Refused(result);
    }

    /// <summary>Settles a send whose answer never arrived, so the client can safely go on with a new one.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedMailboxRequestProperties>>> CloseRequest(
        [FromBody] MailboxRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await messages.CloseSendRequestAsync(Owner, request.RequestId, cancellationToken);
        return result.Value is { } closed ? Ok(Resources.Closed(closed)) : Refused(result);
    }

    private ObjectResult Refused<T>(MessageResult<T> result)
        where T : class =>
        DeviceErrorResults.Create(HttpContext, MessageErrors.ToApiException(result));
}
