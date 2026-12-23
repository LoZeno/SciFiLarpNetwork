using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Messages players send. The receipt is the same whatever was reached, so a sender cannot tell an unknown name, an
/// unknown network, and an inbox with no network in common apart. The sender inbox is looked up from the signed-in
/// character and network; an inbox never changes character or network, so the lookup cannot go stale. A closed inbox
/// counts as none: its owner is told only that it has no inbox there.
/// </summary>
internal sealed class PlayerMessageService(
    AttributedSessionFactory sessions,
    MessageSending sending,
    ClientRequestStore requests) : IPlayerMessageService
{
    private const string SendAction = "message/send";

    public async Task<MessageResult<SentMessageReceipt>> SendMessageAsync(MessageOwner owner, Guid requestId,
        PlayerMessageDraft draft, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.InvalidRequestId);
        }

        if (MessageDraftValidator.Validate(draft) is { } invalid)
        {
            return MessageResults.Failure<SentMessageReceipt>(invalid);
        }

        if (MessageDraftValidator.MalformedAddresses(draft) is { Count: > 0 } malformed)
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.InvalidAddresses, malformed);
        }

        if (ContentBodyMedia.HasImages(draft.Body!))
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.PlayerMediaNotAllowed);
        }

        if (await OpenInboxIdAsync(owner, cancellationToken) is not { } senderInboxId)
        {
            return MessageResults.Failure<SentMessageReceipt>(MessageOutcome.NoSenderInbox);
        }

        var request = ClientRequest.Create(owner.CharacterId, SendAction, requestId, new
        {
            owner.NetworkId,
            Addresses = draft.DistinctRecipientAddresses,
            Contacts = draft.DistinctContacts,
            draft.ToReplySender,
            draft.Title,
            draft.Body,
            draft.ReplyToMessageId,
            AttachmentFileIds = draft.DistinctAttachmentFileIds
        });
        var sent = await sending.SendAsync(
            new OutgoingMessage(Guid.NewGuid(), senderInboxId, [], Recipients(draft), draft.Title!.Trim(), draft.Body!,
                draft.ReplyToMessageId, request, owner.CharacterId, draft.DistinctAttachmentFileIds),
            cancellationToken);
        return sent.Outcome == MessageOutcome.ClosedSenderInbox
            ? MessageResults.Failure<SentMessageReceipt>(MessageOutcome.NoSenderInbox)
            : sent.Value is { } message
                ? MessageResults.Success(Receipt(message))
                : MessageResults.Recast<MessageDocument, SentMessageReceipt>(sent);
    }

    public async Task<MessageResult<ClosedMessageRequest>> CloseSendRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<ClosedMessageRequest>(MessageOutcome.InvalidRequestId);
        }

        if (await OpenInboxIdAsync(owner, cancellationToken) is null)
        {
            return MessageResults.Failure<ClosedMessageRequest>(MessageOutcome.NoSenderInbox);
        }

        if (await requests.CloseAsync(owner.CharacterId, SendAction, requestId, cancellationToken) is not { } first)
        {
            return MessageResults.Success(new ClosedMessageRequest(null));
        }

        await using var session = sessions.QuerySession();
        var message = await session.LoadAsync<MessageDocument>(first.RecordId, cancellationToken);
        return MessageResults.Success(new ClosedMessageRequest(message is null ? null : Receipt(message)));
    }

    private static IReadOnlyList<PlayerRecipient> Recipients(PlayerMessageDraft draft) =>
    [
        .. draft.ToReplySender ? [PlayerRecipient.ReplySender] : Array.Empty<PlayerRecipient>(),
        .. draft.DistinctContacts.Select(PlayerRecipient.Picked),
        .. draft.DistinctRecipientAddresses.Select(PlayerRecipient.Typed)
    ];

    private static SentMessageReceipt Receipt(MessageDocument message) => new(message.Id, message.SentAtUtc);

    private async Task<Guid?> OpenInboxIdAsync(MessageOwner owner, CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        return await session.FindOpenInboxIdAsync(owner, cancellationToken);
    }
}
