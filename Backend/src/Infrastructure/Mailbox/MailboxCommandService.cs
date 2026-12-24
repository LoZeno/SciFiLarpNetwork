using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>
/// Marks are appended to the one mailbox stream of the inbox, so two marks saved at the same moment, even on different
/// messages, race for the stream's next version. The loser has written nothing, so it runs again from fresh state: it
/// finds the entry, its read state and the hide request as the winner left them.
/// </summary>
internal sealed class MailboxCommandService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    IStorageCopyService copies,
    TimeProvider timeProvider) : IMailboxCommandService
{
    private const string HideAction = "mailbox/hide";

    /// <summary>How many times a mark runs before a lost race is let through as a failure.</summary>
    private const int MarkAttempts = 10;

    public Task<MessageResult<MailboxSummary>> MarkReadAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default) =>
        RetriedAsync(() => MarkReadOnceAsync(owner, messageId, cancellationToken));

    public Task<MessageResult<MailboxSummary>> HideAsync(MessageOwner owner, Guid requestId, MailboxView view,
        Guid messageId, CancellationToken cancellationToken = default) =>
        RetriedAsync(() => HideOnceAsync(owner, requestId, view, messageId, cancellationToken));

    private static async Task<TResult> RetriedAsync<TResult>(Func<Task<TResult>> attempt)
    {
        for (var tried = 1; ; tried++)
        {
            try
            {
                return await attempt();
            }
            catch (Exception exception) when (tried < MarkAttempts &&
                exception is ConcurrencyException or ExistingStreamIdCollisionException)
            {
                // Another mark on this inbox was saved first; nothing of this one was written.
            }
        }
    }

    private async Task<MessageResult<MailboxSummary>> MarkReadOnceAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.NoSenderInbox);
        }

        if (await session.FindVisibleEntryAsync(inboxId, MailboxView.Inbox, messageId, cancellationToken) is not { } entry)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.NotFound);
        }

        if (!entry.IsRead)
        {
            session.Events.Append(MailboxRules.MailboxId(inboxId),
                new MailboxMessageRead(MailboxRules.MailboxId(inboxId), inboxId, messageId, timeProvider.GetUtcNow()));
            await session.SaveChangesAsync(cancellationToken);
        }

        return await SummaryAsync(inboxId, cancellationToken);
    }

    public async Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(MessageOwner owner, Guid requestId,
        MailboxView view, Guid messageId, Guid? attachmentId, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new StorageResult<SavedStorageItem>(StorageOutcome.InvalidRequestId, null);
        }

        StorageCopy? copy;
        await using (var session = sessions.QuerySession())
        {
            if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
            {
                return new StorageResult<SavedStorageItem>(StorageOutcome.NoSenderInbox, null);
            }

            var message = await session.FindVisibleEntryAsync(inboxId, view, messageId, cancellationToken) is not null
                ? await session.LoadAsync<MessageDocument>(messageId, cancellationToken)
                : null;
            copy = message is null ? null : Copy(message, attachmentId);
        }

        return copy is null
            ? new StorageResult<SavedStorageItem>(StorageOutcome.NotFound, null)
            : await copies.CopyAsync(new StorageOwner(owner.CharacterId, owner.NetworkId), requestId, copy,
                cancellationToken);
    }

    private async Task<MessageResult<MailboxSummary>> HideOnceAsync(MessageOwner owner, Guid requestId, MailboxView view,
        Guid messageId, CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(owner.CharacterId, HideAction, requestId, new { owner.NetworkId, view, messageId });
        await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.NoSenderInbox);
        }

        var (match, _) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        if (match != ClientRequestMatch.New)
        {
            return await KnownAsync(match, inboxId, cancellationToken);
        }

        if (await session.FindVisibleEntryAsync(inboxId, view, messageId, cancellationToken) is null)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.NotFound);
        }

        var mailboxId = MailboxRules.MailboxId(inboxId);
        session.Events.Append(mailboxId, new MailboxMessageHidden(mailboxId, inboxId, messageId, view, timeProvider.GetUtcNow()));
        requests.SaveResult(session, request, new SavedClientRequest(messageId, RecordVersion: 1));
        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (DocumentAlreadyExistsException)
        {
            // Another copy of the request, or its closing, was saved first.
            await using var query = sessions.QuerySession();
            var (known, _) = await ClientRequestStore.FindAsync(query, request, cancellationToken);
            return await KnownAsync(known, inboxId, cancellationToken);
        }

        return await SummaryAsync(inboxId, cancellationToken);
    }

    public async Task<MessageResult<ClosedHideRequest>> CloseHideRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<ClosedHideRequest>(MessageOutcome.InvalidRequestId);
        }

        await using (var query = sessions.QuerySession())
        {
            if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is null)
            {
                return MessageResults.Failure<ClosedHideRequest>(MessageOutcome.NoSenderInbox);
            }
        }

        var first = await requests.CloseAsync(owner.CharacterId, HideAction, requestId, cancellationToken);
        return MessageResults.Success(new ClosedHideRequest(first is not null));
    }

    private async Task<MessageResult<MailboxSummary>> KnownAsync(ClientRequestMatch match, Guid inboxId,
        CancellationToken cancellationToken) =>
        match switch
        {
            ClientRequestMatch.Repeated => await SummaryAsync(inboxId, cancellationToken),
            ClientRequestMatch.Cancelled => MessageResults.Failure<MailboxSummary>(MessageOutcome.RequestCancelled),
            _ => MessageResults.Failure<MailboxSummary>(MessageOutcome.RequestIdInUse)
        };

    private async Task<MessageResult<MailboxSummary>> SummaryAsync(Guid inboxId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return MessageResults.Success(new MailboxSummary(await query.CountUnreadAsync(inboxId, cancellationToken)));
    }

    private static StorageCopy? Copy(MessageDocument message, Guid? attachmentId) =>
        attachmentId is { } id
            ? message.AttachmentList.FirstOrDefault(attachment => attachment.AttachmentId == id) is { } attachment
                ? new StorageCopy(attachment.Title, attachment.Body,
                    new StorageCopySource(StorageCopySourceKind.Attachment, attachment.AttachmentId))
                : null
            : new StorageCopy(message.Title, message.Body, new StorageCopySource(StorageCopySourceKind.Message, message.Id));
}
