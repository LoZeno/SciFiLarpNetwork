using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Messages;

/// <param name="MessageId">Chosen by the client once per message, so a repeated submission does not send it twice.</param>
/// <param name="SenderInboxId">The inbox it is sent from; it must be open.</param>
/// <param name="RecipientInboxIds">The inboxes it is sent to; those it cannot reach are marked as not delivered.</param>
/// <param name="ReplyToMessageId">The message this one replies to, if any.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MessageSendRequest(
    [property: JsonRequired] Guid MessageId,
    [property: JsonRequired] Guid SenderInboxId,
    [property: JsonRequired] IReadOnlyList<Guid> RecipientInboxIds,
    string? Title,
    string? Body,
    Guid? ReplyToMessageId)
{
    public MessageDraft ToDraft() => new(MessageId, SenderInboxId, RecipientInboxIds, Title, Body, ReplyToMessageId);
}
