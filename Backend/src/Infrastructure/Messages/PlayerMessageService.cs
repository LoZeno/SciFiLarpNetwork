using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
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

        var checkedDraft = await CheckWrittenAsync(owner, draft, cancellationToken);
        if (checkedDraft.Value is not { InboxId: var senderInboxId })
        {
            return MessageResults.Recast<SendingInbox, SentMessageReceipt>(checkedDraft);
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
            AttachmentFileIds = draft.DistinctAttachmentFileIds,
            draft.Encryption?.EncryptionRequestId
        });
        var sent = await sending.SendAsync(
            new OutgoingMessage(Guid.NewGuid(), senderInboxId, [], Recipients(draft), draft.Title!.Trim(), draft.Body!,
                draft.ReplyToMessageId, request, owner.CharacterId, draft.DistinctAttachmentFileIds,
                draft.Encryption, draft.AttachmentLevels),
            cancellationToken);
        return sent.Outcome == MessageOutcome.ClosedSenderInbox
            ? MessageResults.Failure<SentMessageReceipt>(MessageOutcome.NoSenderInbox)
            : sent.Value is { } message
                ? MessageResults.Success(Receipt(message))
                : MessageResults.Recast<MessageDocument, SentMessageReceipt>(sent);
    }

    public async Task<MessageResult<SendingInbox>> CheckDraftAsync(MessageOwner owner, PlayerMessageDraft draft,
        CancellationToken cancellationToken = default)
    {
        var checkedDraft = await CheckWrittenAsync(owner, draft, cancellationToken);
        if (checkedDraft.Value is null || draft.DistinctAttachmentFileIds.Count == 0)
        {
            return checkedDraft;
        }

        await using var session = sessions.QuerySession();
        var storage = await session.LoadAsync<StorageDocument>(
            StorageRules.StreamId(owner.CharacterId, owner.NetworkId), cancellationToken);
        Guid[] missing =
            [.. draft.DistinctAttachmentFileIds.Where(fileId => StorageTrees.CurrentFile(storage, fileId) is null)];
        return missing.Length > 0
            ? MessageResults.Failure<SendingInbox>(MessageOutcome.AttachmentNotFound, missing)
            : checkedDraft;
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

    /// <summary>Checks what the player wrote and that the owner has an open inbox to send from.</summary>
    private async Task<MessageResult<SendingInbox>> CheckWrittenAsync(MessageOwner owner, PlayerMessageDraft draft,
        CancellationToken cancellationToken)
    {
        if (MessageDraftValidator.Validate(draft) is { } invalid)
        {
            return MessageResults.Failure<SendingInbox>(invalid);
        }

        if (MessageDraftValidator.MalformedAddresses(draft) is { Count: > 0 } malformed)
        {
            return MessageResults.Failure<SendingInbox>(MessageOutcome.InvalidAddresses, malformed);
        }

        if (ContentBodyMedia.HasImages(draft.Body!))
        {
            return MessageResults.Failure<SendingInbox>(MessageOutcome.PlayerMediaNotAllowed);
        }

        return await OpenInboxIdAsync(owner, cancellationToken) is { } inboxId
            ? MessageResults.Success(new SendingInbox(inboxId))
            : MessageResults.Failure<SendingInbox>(MessageOutcome.NoSenderInbox);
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
