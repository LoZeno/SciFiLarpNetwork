using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Messages players send to typed addresses. The receipt is the same whatever was reached, so a sender cannot tell an
/// unknown name, an unknown network, and an inbox with no network in common apart.
/// </summary>
internal sealed class PlayerMessageService(MessageSending sending) : IPlayerMessageService
{
    public async Task<MessageResult<SentMessageReceipt>> SendMessageAsync(AddressedMessageDraft draft,
        CancellationToken cancellationToken = default)
    {
        if (MessageDraftValidator.Validate(draft) is { } invalid)
        {
            return MessageResults.Failure<SentMessageReceipt>(invalid);
        }

        if (MessageDraftValidator.MalformedAddresses(draft) is { Count: > 0 } malformed)
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.InvalidAddresses, malformed);
        }

        var sent = await sending.SendAsync(
            new OutgoingMessage(draft.MessageId, draft.SenderInboxId, [], draft.DistinctRecipientAddresses,
                draft.Title!.Trim(), draft.Body!, draft.ReplyToMessageId),
            cancellationToken);
        return sent.Value is { } message
            ? MessageResults.Success(new SentMessageReceipt(message.Id, message.SentAtUtc))
            : MessageResults.Recast<MessageDocument, SentMessageReceipt>(sent);
    }
}
