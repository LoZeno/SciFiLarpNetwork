using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Api.Storages;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Localization.Text;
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
public sealed class MailboxController(
    IMailboxService mailbox,
    IMailboxCommandService commands,
    IPlayerMessageService messages,
    IInboxEncryptionService inboxEncryption,
    IEncryptionRequestService encryptionRequests,
    IApplicationText text) : ControllerBase
{
    private MailboxResources Resources => new(text, Request.PathBase);

    private MessageOwner Owner
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new MessageOwner(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<MailboxProperties>>> GetMailbox(CancellationToken cancellationToken)
    {
        var result = await mailbox.GetMailboxAsync(Owner, cancellationToken);
        return result.Value is { } summary ? Ok(Resources.Mailbox(summary)) : Refused(result);
    }

    [HttpGet("inbox")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<MailboxPageProperties>>> GetInbox(
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await mailbox.GetInboxAsync(Owner, page, cancellationToken);
        return result.Value is { } list ? Ok(Resources.Inbox(list)) : Refused(result);
    }

    [HttpGet("sent")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<MailboxPageProperties>>> GetSent(
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await mailbox.GetSentAsync(Owner, page, cancellationToken);
        return result.Value is { } list ? Ok(Resources.Sent(list)) : Refused(result);
    }

    [HttpGet("inbox/{messageId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<ReceivedMessageProperties>>> GetReceivedMessage(
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var result = await mailbox.GetReceivedMessageAsync(Owner, messageId, cancellationToken);
        return result.Value is { } message ? Ok(Resources.Received(message)) : Refused(result);
    }

    [HttpGet("sent/{messageId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<SentMessageDetailsProperties>>> GetSentMessage(
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var result = await mailbox.GetSentMessageAsync(Owner, messageId, cancellationToken);
        return result.Value is { } message ? Ok(Resources.SentDetails(message)) : Refused(result);
    }

    [HttpPost("sent")]
    public async Task<ActionResult<SirenEntity<SentMessageProperties>>> SendMessage(
        [FromBody] PlayerMessageSendRequest request,
        CancellationToken cancellationToken)
    {
        var result = await messages.SendMessageAsync(Owner, request.RequestId,
            request.ToDraft(HttpContext.EncryptionOwner.SessionId), cancellationToken);
        return result.Value is { } receipt
            ? Created(Resources.SentMessagePath(receipt.MessageId), Resources.Sent(receipt))
            : Refused(result);
    }

    /// <summary><b>Encrypt and send</b>: asks for a helper, once the draft is one that could be sent.</summary>
    [HttpPost("encryption-requests")]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestEncryption(
        [FromBody] MessageEncryptionRequest request,
        CancellationToken cancellationToken)
    {
        var draft = await messages.CheckDraftAsync(Owner, request.ToDraft(), cancellationToken);
        if (draft.Value is not { } inbox)
        {
            return Refused(draft);
        }

        var result = await encryptionRequests.RequestForMessageAsync(HttpContext.EncryptionOwner, inbox.InboxId,
            cancellationToken);
        return Requested(result);
    }

    /// <summary><b>Encrypt</b> on the Messages page: asks for a helper for the whole inbox.</summary>
    [HttpPost("inbox/encryption-requests")]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestInboxEncryption(
        CancellationToken cancellationToken) =>
        Requested(await encryptionRequests.RequestForInboxAsync(HttpContext.EncryptionOwner, cancellationToken));

    /// <summary>The owner confirms an approved encryption request, which saves the helper's level.</summary>
    [HttpPost("inbox/encryption")]
    public async Task<ActionResult<SirenEntity<MailboxProperties>>> EncryptInbox(
        [FromBody] InboxEncryptionConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var result = await inboxEncryption.EncryptAsync(Owner, request.RequestId,
            request.ToEncryption(HttpContext.EncryptionOwner.SessionId), cancellationToken);
        return result.Value is { } summary ? Ok(Resources.Mailbox(summary)) : Refused(result);
    }

    /// <summary>Marks a received message read; marking it again changes nothing.</summary>
    [HttpPost("inbox/{messageId:guid}/read")]
    public async Task<ActionResult<SirenEntity<MailboxProperties>>> MarkRead(
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var result = await commands.MarkReadAsync(Owner, messageId, cancellationToken);
        return result.Value is { } summary ? Ok(Resources.Marked(summary)) : Refused(result);
    }

    [HttpPost("{view:regex(^(inbox|sent)$)}/{messageId:guid}/hidden")]
    public async Task<ActionResult<SirenEntity<MailboxProperties>>> Hide(
        string view,
        Guid messageId,
        [FromBody] MailboxHideRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.HideAsync(Owner, request.RequestId,
            view == "inbox" ? MailboxView.Inbox : MailboxView.Sent, messageId, cancellationToken);
        return result.Value is { } summary ? Ok(Resources.Marked(summary)) : Refused(result);
    }

    /// <summary><b>Save to Storage</b>: copies the message to the top folder of the character's Storage.</summary>
    [HttpPost("{view:regex(^(inbox|sent)$)}/{messageId:guid}/saved-copies")]
    public Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> SaveMessage(
        string view,
        Guid messageId,
        [FromBody] MailboxSaveRequest request,
        CancellationToken cancellationToken) =>
        SaveAsync(view, messageId, null, request, cancellationToken);

    /// <summary><b>Save to Storage</b>: copies one attachment, as the message keeps it, to the top folder.</summary>
    [HttpPost("{view:regex(^(inbox|sent)$)}/{messageId:guid}/attachments/{attachmentId:guid}/saved-copies")]
    public Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> SaveAttachment(
        string view,
        Guid messageId,
        Guid attachmentId,
        [FromBody] MailboxSaveRequest request,
        CancellationToken cancellationToken) =>
        SaveAsync(view, messageId, attachmentId, request, cancellationToken);

    /// <summary>Settles a request whose answer never arrived, so the client can safely go on with a new one.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedMailboxRequestProperties>>> CloseRequest(
        [FromBody] MailboxRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Action == MailboxAction.Hide)
        {
            var hidden = await commands.CloseHideRequestAsync(Owner, request.RequestId, cancellationToken);
            return hidden.Value is { } closedHide ? Ok(Resources.Closed(closedHide)) : Refused(hidden);
        }

        if (request.Action == MailboxAction.EncryptInbox)
        {
            var encrypted = await inboxEncryption.CloseRequestAsync(Owner, request.RequestId, cancellationToken);
            return encrypted.Value is { } closedEncryption ? Ok(Resources.Closed(closedEncryption)) : Refused(encrypted);
        }

        var result = await messages.CloseSendRequestAsync(Owner, request.RequestId, cancellationToken);
        return result.Value is { } closed ? Ok(Resources.Closed(closed)) : Refused(result);
    }

    private async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> SaveAsync(string view, Guid messageId,
        Guid? attachmentId, MailboxSaveRequest request, CancellationToken cancellationToken)
    {
        var result = await commands.SaveToStorageAsync(Owner, request.RequestId,
            view == "inbox" ? MailboxView.Inbox : MailboxView.Sent, messageId, attachmentId,
            request.AcceptsLessProtectedCopy, cancellationToken);
        return result.Value is { } saved
            ? Created(new StorageResources(text, Request.PathBase).FilePath(saved.ItemId), Resources.Saved(saved))
            : DeviceErrorResults.Create(HttpContext, StorageErrors.ToApiException(result.Outcome));
    }

    private ActionResult<SirenEntity<EncryptionRequestProperties>> Requested(EncryptionResult<EncryptionRequest> result)
    {
        var resources = new EncryptionRequestResources(text, Request.PathBase);
        return result.Value is { } created
            ? Created(resources.RequestPath(created.EncryptionRequestId), resources.Request(created))
            : DeviceErrorResults.Create(HttpContext, EncryptionErrors.ToApiException(result.Outcome));
    }

    private ObjectResult Refused<T>(MessageResult<T> result)
        where T : class =>
        DeviceErrorResults.Create(HttpContext, MessageErrors.ToApiException(result));
}
