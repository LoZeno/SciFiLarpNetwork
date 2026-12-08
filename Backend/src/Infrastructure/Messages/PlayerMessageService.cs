using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Messages players send to typed addresses. The receipt is the same whatever was reached, so a sender cannot tell an
/// unknown name, an unknown network, and an inbox with no network in common apart. The sender inbox is looked up from
/// the signed-in character and network; an inbox never changes character or network, so the lookup cannot go stale.
/// </summary>
internal sealed class PlayerMessageService(AttributedSessionFactory sessions, MessageSending sending) : IPlayerMessageService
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

        if (await SenderInboxIdAsync(draft, cancellationToken) is not { } senderInboxId)
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.NoSenderInbox);
        }

        var sent = await sending.SendAsync(
            new OutgoingMessage(draft.MessageId, senderInboxId, [], draft.DistinctRecipientAddresses,
                draft.Title!.Trim(), draft.Body!, draft.ReplyToMessageId, ReplyMustHaveReachedSender: true),
            cancellationToken);
        return sent.Value is { } message
            ? MessageResults.Success(new SentMessageReceipt(message.Id, message.SentAtUtc))
            : MessageResults.Recast<MessageDocument, SentMessageReceipt>(sent);
    }

    private async Task<Guid?> SenderInboxIdAsync(AddressedMessageDraft draft, CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        var inboxIds = await session.Query<InboxDocument>()
            .Where(inbox => inbox.CharacterId == draft.SenderCharacterId && inbox.NetworkId == draft.SenderNetworkId)
            .Select(inbox => inbox.Id)
            .ToListAsync(cancellationToken);
        return inboxIds.Count == 0 ? null : inboxIds[0];
    }
}
