using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Addresses">The recipients typed as addresses.</param>
/// <param name="ToReplySender">Whether the answered message's sender, as the reply filled it in, is a recipient; left out means no.</param>
/// <param name="AttachmentFileIds">Files of the sender's Storage on the network, copied when the message is sent.</param>
/// <param name="Contacts">Picked contacts that follow an inbox; a contact added by hand is sent in <paramref name="Addresses"/>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlayerMessageSendRequest(
    [property: JsonRequired] Guid RequestId,
    IReadOnlyList<string>? Addresses,
    bool? ToReplySender,
    [Required(AllowEmptyStrings = true)] string Title,
    [Required(AllowEmptyStrings = true)] string Body,
    Guid? ReplyToMessageId,
    IReadOnlyList<PickedContactRequest>? Contacts = null,
    IReadOnlyList<Guid>? AttachmentFileIds = null)
{
    public PlayerMessageDraft ToDraft() =>
        new(Addresses ?? [], Title, Body, ReplyToMessageId, ToReplySender ?? false,
            [.. (Contacts ?? []).Select(contact => contact.ToContact())], AttachmentFileIds);
}
