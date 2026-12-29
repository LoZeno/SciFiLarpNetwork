using Marten;
using Marten.Pagination;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>
/// Reads a player's mailbox. A sender is shown only as its inbox is called now; a received message never shows its other
/// recipients, and a sent one shows each address as it was given, never its inbox or its delivery.
/// </summary>
internal sealed class MailboxService(AttributedSessionFactory sessions, IContentBlockService contentBlocks) : IMailboxService
{
    public async Task<MessageResult<MailboxSummary>> GetMailboxAsync(MessageOwner owner,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.FindOpenInboxIdAsync(owner, cancellationToken) is { } inboxId
            ? MessageResults.Success(await session.LoadSummaryAsync(inboxId, cancellationToken))
            : MessageResults.Failure<MailboxSummary>(MessageOutcome.NoSenderInbox);
    }

    public async Task<MessageResult<MailboxPage<ReceivedMessageSummary>>> GetInboxAsync(MessageOwner owner, int pageNumber,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return MessageResults.Failure<MailboxPage<ReceivedMessageSummary>>(MessageOutcome.NoSenderInbox);
        }

        var (entries, messages) = await PageAsync(session, inboxId, MailboxView.Inbox, pageNumber, cancellationToken);
        var senders = await MessageInboxes.LoadAsync(session, messages.Values.Select(message => message.SenderInboxId),
            cancellationToken);
        return MessageResults.Success(ToPage(entries, entry => new ReceivedMessageSummary(
            entry.MessageId,
            messages[entry.MessageId].Title,
            Sender(senders, messages[entry.MessageId]),
            entry.SentAtUtc,
            entry.IsRead,
            messages[entry.MessageId].EncryptionLevel)));
    }

    public async Task<MessageResult<MailboxPage<SentMessageSummary>>> GetSentAsync(MessageOwner owner, int pageNumber,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return MessageResults.Failure<MailboxPage<SentMessageSummary>>(MessageOutcome.NoSenderInbox);
        }

        var (entries, messages) = await PageAsync(session, inboxId, MailboxView.Sent, pageNumber, cancellationToken);
        return MessageResults.Success(ToPage(entries, entry => new SentMessageSummary(
            entry.MessageId,
            messages[entry.MessageId].Title,
            Addresses(messages[entry.MessageId]),
            entry.SentAtUtc,
            messages[entry.MessageId].EncryptionLevel)));
    }

    public async Task<MessageResult<ReceivedMessage>> GetReceivedMessageAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var (outcome, entry, message) = await FindAsync(session, owner, MailboxView.Inbox, messageId, cancellationToken);
        if (entry is null || message is null)
        {
            return MessageResults.Failure<ReceivedMessage>(outcome);
        }

        var senders = await MessageInboxes.LoadAsync(session, [message.SenderInboxId], cancellationToken);
        return MessageResults.Success(new ReceivedMessage(
            message.Id,
            message.Title,
            Sender(senders, message),
            message.SentAtUtc,
            entry.IsRead,
            await contentBlocks.BuildAsync(message.Body, cancellationToken),
            message.ReplyToMessageId,
            await AttachmentsAsync(message, cancellationToken),
            message.EncryptionLevel,
            await LessProtectedCopyAsync(session, owner, entry.InboxId, message, cancellationToken)));
    }

    public async Task<MessageResult<SentMessage>> GetSentMessageAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var (outcome, entry, message) = await FindAsync(session, owner, MailboxView.Sent, messageId, cancellationToken);
        if (entry is null || message is null)
        {
            return MessageResults.Failure<SentMessage>(outcome);
        }

        return MessageResults.Success(new SentMessage(
            message.Id,
            message.Title,
            Addresses(message),
            message.SentAtUtc,
            await contentBlocks.BuildAsync(message.Body, cancellationToken),
            message.ReplyToMessageId,
            await AttachmentsAsync(message, cancellationToken),
            message.EncryptionLevel,
            await LessProtectedCopyAsync(session, owner, entry.InboxId, message, cancellationToken)));
    }

    /// <summary>A message is as protected as the higher of its own level and that of the inbox it is read in.</summary>
    private static async Task<LessProtectedCopy?> LessProtectedCopyAsync(IQuerySession session, MessageOwner owner,
        Guid inboxId, MessageDocument message, CancellationToken cancellationToken) =>
        LessProtectedCopy.Of(
            Math.Max(message.EncryptionLevel, await session.LoadInboxLevelAsync(inboxId, cancellationToken)),
            await session.LoadStorageLevelAsync(owner.CharacterId, owner.NetworkId, cancellationToken));

    private async Task<IReadOnlyList<MailboxAttachment>> AttachmentsAsync(MessageDocument message,
        CancellationToken cancellationToken)
    {
        var attachments = new List<MailboxAttachment>();
        foreach (var attachment in message.AttachmentList)
        {
            attachments.Add(new MailboxAttachment(attachment.AttachmentId, attachment.Title,
                await contentBlocks.BuildAsync(attachment.Body, cancellationToken)));
        }

        return attachments;
    }

    private static async Task<(MessageOutcome Outcome, MailboxEntryDocument? Entry, MessageDocument? Message)> FindAsync(
        IQuerySession session,
        MessageOwner owner,
        MailboxView view,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return (MessageOutcome.NoSenderInbox, null, null);
        }

        var entry = await session.FindVisibleEntryAsync(inboxId, view, messageId, cancellationToken);
        var message = entry is null ? null : await session.LoadAsync<MessageDocument>(messageId, cancellationToken);
        return (MessageOutcome.NotFound, entry, message);
    }

    private static async Task<(IPagedList<MailboxEntryDocument> Entries, IReadOnlyDictionary<Guid, MessageDocument> Messages)>
        PageAsync(IQuerySession session, Guid inboxId, MailboxView view, int pageNumber, CancellationToken cancellationToken)
    {
        var entries = await Visible(session, inboxId, view)
            .OrderByDescending(entry => entry.SentAtUtc)
            .ThenByDescending(entry => entry.MessageId)
            .ToExistingPageAsync(pageNumber, MailboxRules.PageSize, cancellationToken);
        Guid[] messageIds = [.. entries.Select(entry => entry.MessageId)];
        var messages = messageIds.Length == 0
            ? new Dictionary<Guid, MessageDocument>()
            : (await session.LoadManyAsync<MessageDocument>(cancellationToken, messageIds)).ToDictionary(message => message.Id);
        return (entries, messages);
    }

    private static IQueryable<MailboxEntryDocument> Visible(IQuerySession session, Guid inboxId, MailboxView view) =>
        session.Query<MailboxEntryDocument>()
            .Where(entry => entry.InboxId == inboxId && entry.View == view && !entry.IsHidden);

    private static MailboxPage<T> ToPage<T>(IPagedList<MailboxEntryDocument> entries, Func<MailboxEntryDocument, T> map) =>
        new([.. entries.Select(map)], (int)entries.PageNumber, Math.Max(1, (int)entries.PageCount), entries.TotalItemCount);

    private static MailboxSender Sender(MessageInboxes inboxes, MessageDocument message)
    {
        var (address, name) = inboxes.AddressAndName(message.SenderInboxId);
        return new MailboxSender(address, name);
    }

    private static IReadOnlyList<string> Addresses(MessageDocument message) =>
        [.. message.Recipients.Select(recipient => recipient.Address)];
}
