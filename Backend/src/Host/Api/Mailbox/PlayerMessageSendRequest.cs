using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Addresses">The recipients typed as addresses.</param>
/// <param name="ToReplySender">Whether the answered message's sender, as the reply filled it in, is a recipient; left out means no.</param>
/// <param name="AttachmentFileIds">Files of the sender's Storage on the network, copied when the message is sent.</param>
/// <param name="Contacts">Picked contacts that follow an inbox; a contact added by hand is sent in <paramref name="Addresses"/>.</param>
/// <param name="EncryptionRequestId">The approved encryption request, which holds the level; left out to send without one.</param>
/// <param name="AttachmentLevels">The attachment levels the draft showed; a file left out counts as 0.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlayerMessageSendRequest(
    [property: JsonRequired] Guid RequestId,
    IReadOnlyList<string>? Addresses,
    bool? ToReplySender,
    [Required(AllowEmptyStrings = true)] string Title,
    [Required(AllowEmptyStrings = true)] string Body,
    Guid? ReplyToMessageId,
    IReadOnlyList<PickedContactRequest>? Contacts = null,
    IReadOnlyList<Guid>? AttachmentFileIds = null,
    Guid? EncryptionRequestId = null,
    IReadOnlyList<ShownAttachmentLevelRequest>? AttachmentLevels = null)
{
    /// <param name="senderSessionId">The sender's character session, which the encryption request belongs to.</param>
    public PlayerMessageDraft ToDraft(Guid senderSessionId) =>
        new(Addresses ?? [], Title, Body, ReplyToMessageId, ToReplySender ?? false,
            [.. (Contacts ?? []).Select(contact => contact.ToContact())], AttachmentFileIds,
            EncryptionRequestId is { } id ? new EncryptionProof(id, senderSessionId) : null,
            [.. (AttachmentLevels ?? []).Select(shown => shown.ToShownLevel())]);
}
