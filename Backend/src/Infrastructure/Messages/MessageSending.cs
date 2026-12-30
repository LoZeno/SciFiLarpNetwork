using JasperFx;
using JasperFx.Events;
using Marten;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Sends messages for administrators and players. A message is its own stream. An administrator's client chooses its
/// identifier, so a repeated submission collides with the message already sent instead of sending it twice. A player's
/// client chooses only a client request id, saved in the same transaction as the message, so of two copies of one send,
/// or of a send and the closing of its id, only one commits. Delivery is
/// decided once, here, by <see cref="MessageRouting"/>; an inbox created or reopened later never gets the message. A
/// send that places media, in its body or in an attached file's copy, tells the media through
/// <see cref="MediaReferences"/>.
/// </summary>
internal sealed partial class MessageSending(
    AttributedSessionFactory sessions,
    MediaReferences mediaReferences,
    ClientRequestStore requests,
    TimeProvider timeProvider,
    ILogger<MessageSending> logger)
{
    /// <summary>
    /// Each lost commit means another change was saved. Sends placing the same media item lock it and take turns (see
    /// <see cref="MediaReferences"/>), so many players attaching one picture at once all commit; a commit is lost only to
    /// a removal of a placed item or to another copy of the same submission. Beyond five tries the send fails with an
    /// error instead of looping without end.
    /// </summary>
    private const int MaximumSendAttempts = 5;

    private static readonly ContentBodyOutcomes<MessageOutcome> BodyOutcomes = new(
        ExternalImage: MessageOutcome.ExternalImage,
        MissingMediaText: MessageOutcome.MissingMediaText,
        InvalidMediaReference: MessageOutcome.InvalidMediaReference,
        TooManyMedia: MessageOutcome.TooManyMedia,
        UnknownMedia: MessageOutcome.UnknownMedia,
        OptionsOnPicture: MessageOutcome.OptionsOnPicture);

    /// <summary>Sends the message, or returns the one already sent with this identifier and the same content.</summary>
    public async Task<MessageResult<MessageDocument>> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        var body = ContentBodyMedia.Check(message.Body, MessageTexts.MaximumMediaPerMessage);
        if (BodyOutcomes.Map(body.Problem) is { } refused)
        {
            return MessageResults.Failure<MessageDocument>(refused);
        }

        for (var attempt = 1; attempt <= MaximumSendAttempts; attempt++)
        {
            if (await TrySendAsync(message, body, cancellationToken) is { } answer)
            {
                return answer;
            }

            LogLostCommit(message.MessageId, attempt);
        }

        LogGaveUp(message.MessageId, MaximumSendAttempts);
        throw new InvalidOperationException(
            $"Sending message {message.MessageId:D} lost its commit {MaximumSendAttempts} times in a row.");
    }

    /// <summary>
    /// Sends the message on the data as it is now. When the commit loses to a change of a placed media item (its removal,
    /// or another message placing it), or to a copy of the same submission that placed it first, nothing was written and
    /// <see langword="null"/> asks for another try, which then sees that change.
    /// </summary>
    private async Task<MessageResult<MessageDocument>?> TrySendAsync(
        OutgoingMessage message,
        ContentBodyCheck body,
        CancellationToken cancellationToken)
    {
        await using var session = message.Request is null
            ? sessions.OpenSession()
            : sessions.OpenSession(message.PlayerCharacterId?.ToString("D"));
        if (message.Request is { } request)
        {
            var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
            if (match != ClientRequestMatch.New)
            {
                return await KnownAsync(session, match, first, cancellationToken);
            }
        }
        else if (await session.LoadAsync<MessageDocument>(message.MessageId, cancellationToken) is { } existing)
        {
            return Repeated(existing, message);
        }

        var source = message.ReplyToMessageId is { } sourceId
            ? await session.LoadAsync<MessageDocument>(sourceId, cancellationToken)
            : null;
        if (message.ReplyToMessageId is not null && source is null)
        {
            return MessageResults.Failure<MessageDocument>(MessageOutcome.UnknownReplySource);
        }

        var routing = await MessageRouting.StartAsync(session, cancellationToken);
        var sender = await routing.SenderAsync(message.SenderInboxId, cancellationToken);
        if (sender.Value is not { } from)
        {
            return MessageResults.Recast<RoutedSender, MessageDocument>(sender);
        }

        if (message.IsFromPlayer && source is not null && !Reached(source, from.Inbox.Id))
        {
            return MessageResults.Failure<MessageDocument>(MessageOutcome.UnknownReplySource);
        }

        var recipients = message.IsFromPlayer
            ? await PlayerTargetsAsync(session, routing, from, message, source, cancellationToken)
            : await routing.InboxesAsync(from, message.ChosenInboxIds, cancellationToken);
        if (recipients.Value is not { } to)
        {
            return MessageResults.Recast<IReadOnlyList<RoutedRecipient>, MessageDocument>(recipients);
        }

        var attached = await AttachmentsAsync(session, from, message.AttachmentFileIds ?? [], cancellationToken);
        if (attached.Value is not { } attachments)
        {
            return MessageResults.Recast<IReadOnlyList<AttachedFile>, MessageDocument>(attached);
        }

        var approved = await ApprovedAsync(session, from, message, cancellationToken);
        if (message.Encryption is not null && approved is null)
        {
            // Another copy of this send may have used the approval after its request id was looked up.
            var (match, first) = await ClientRequestStore.FindAsync(session, message.Request!, cancellationToken);
            return match == ClientRequestMatch.New
                ? MessageResults.Failure<MessageDocument>(MessageOutcome.EncryptionProofInvalid)
                : await KnownAsync(session, match, first, cancellationToken);
        }

        var level = approved?.Aggregate?.Level ?? 0;
        if (RaisedAttachments(attachments, level, message.AttachmentLevels ?? []) is { Length: > 0 } raised)
        {
            return MessageResults.Failure<MessageDocument>(MessageOutcome.AttachmentLevelsChanged, raised);
        }

        if (BodyOutcomes.Map(await mediaReferences.PlaceAsync(session, MediaUser.Messages, message.MessageId,
                [.. body.Embeds, .. attachments.SelectMany(attachment => attachment.Embeds)], [], cancellationToken))
            is { } refused)
        {
            return MessageResults.Failure<MessageDocument>(refused);
        }

        session.Events.StartStream<MessageDocument>(message.MessageId, new MessageSent(
            message.MessageId,
            from.Inbox.Id,
            from.Inbox.CharacterId,
            [.. to.Select(recipient => recipient.Recipient)],
            message.Title,
            message.Body,
            message.ReplyToMessageId,
            [.. body.MediaIds.Concat(attachments.SelectMany(attachment => attachment.Embeds)
                .Select(embed => embed.MediaId)).Distinct()],
            timeProvider.GetUtcNow(),
            [.. attachments.Select(attachment => attachment.Copy)],
            level,
            message.Encryption?.EncryptionRequestId));
        approved?.AppendOne(new EncryptionRequestUsed(approved.Aggregate!.Id, timeProvider.GetUtcNow()));
        if (message.Request is { } sent)
        {
            requests.SaveResult(session, sent, new SavedClientRequest(message.MessageId, RecordVersion: 1));
        }

        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return null;
            }
        }
        catch (DocumentAlreadyExistsException) when (message.Request is { } lost)
        {
            // Another copy of the send, or the closing of its id, committed first.
            await using var query = sessions.QuerySession();
            var (match, first) = await ClientRequestStore.FindAsync(query, lost, cancellationToken);
            return match == ClientRequestMatch.New ? null : await KnownAsync(query, match, first, cancellationToken);
        }
        catch (ExistingStreamIdCollisionException)
        {
            // The same submission committed first, or the identifier names another stream.
            await using var query = sessions.QuerySession();
            return await query.LoadAsync<MessageDocument>(message.MessageId, cancellationToken) is { } committed
                ? Repeated(committed, message)
                : MessageResults.Failure<MessageDocument>(MessageOutcome.MessageIdInUse);
        }

        var saved = await session.LoadAsync<MessageDocument>(message.MessageId, cancellationToken);
        return MessageResults.Success(saved!);
    }

    /// <summary>
    /// A player's reply sender is the answered message's sender inbox, and a picked contact the inbox it follows, whatever
    /// those inboxes are called now. A picked contact that no longer follows the inbox the draft showed refuses the whole
    /// send, so the message never goes to an address the draft did not show.
    /// </summary>
    private static async Task<MessageResult<IReadOnlyList<RoutedRecipient>>> PlayerTargetsAsync(
        IQuerySession session,
        MessageRouting routing,
        RoutedSender from,
        OutgoingMessage message,
        MessageDocument? source,
        CancellationToken cancellationToken)
    {
        var picked = message.PlayerRecipients.Select(recipient => recipient.Contact).OfType<PickedContact>().ToArray();
        var contacts = picked.Length == 0
            ? []
            : (await session.LoadAsync<ContactListDocument>(ContactRules.ListId(from.Inbox.Id), cancellationToken))?.Contacts ?? [];
        string[] missing =
        [
            .. picked
                .Where(contact => !contacts.Any(stored => stored.ContactId == contact.ContactId
                    && stored.LinkedInboxId is not null && stored.LinkVersion == contact.LinkVersion))
                .Select(contact => contact.ContactId.ToString("D"))
        ];
        if (missing.Length > 0)
        {
            return MessageResults.Failure<IReadOnlyList<RoutedRecipient>>(MessageOutcome.ContactNotFound, missing);
        }

        IReadOnlyList<RecipientTarget> targets =
        [
            .. message.PlayerRecipients.Select(recipient => recipient switch
            {
                { IsReplySender: true } => RecipientTarget.Of(source!.SenderInboxId),
                { Contact: { } contact } => RecipientTarget.Of(
                    contacts.First(stored => stored.ContactId == contact.ContactId).LinkedInboxId!.Value),
                _ => RecipientTarget.Of(recipient.Address!)
            })
        ];
        return MessageResults.Success(await routing.TargetsAsync(from, targets, cancellationToken));
    }

    /// <summary>
    /// Copies the attached files of the sender's Storage as they are now. A file no longer there refuses the whole send,
    /// naming every such file, so the draft can mark them. Their pictures and videos, placed by game masters in the
    /// source of an earlier copy, are kept, and the message then uses them too.
    /// </summary>
    private static async Task<MessageResult<IReadOnlyList<AttachedFile>>> AttachmentsAsync(
        IQuerySession session,
        RoutedSender from,
        IReadOnlyList<Guid> fileIds,
        CancellationToken cancellationToken)
    {
        if (fileIds.Count == 0)
        {
            return MessageResults.Success<IReadOnlyList<AttachedFile>>([]);
        }

        var storage = await session.LoadAsync<StorageDocument>(
            StorageRules.StreamId(from.Inbox.CharacterId, from.Inbox.NetworkId), cancellationToken);
        var files = (storage?.Files ?? []).ToDictionary(file => file.Id);
        string[] missing = [.. fileIds.Where(fileId => !files.ContainsKey(fileId)).Select(fileId => fileId.ToString("D"))];
        if (missing.Length > 0)
        {
            return MessageResults.Failure<IReadOnlyList<AttachedFile>>(MessageOutcome.AttachmentNotFound, missing);
        }

        var levels = StorageTrees.LevelsWithinStorage(storage);
        return MessageResults.Success<IReadOnlyList<AttachedFile>>(
        [
            .. fileIds.Select(fileId => files[fileId]).Select(file => new AttachedFile(
                new MessageAttachment(Guid.NewGuid(), file.Id, file.Title, file.Body),
                ContentBodyMedia.Check(file.Body, StorageRules.MaximumMediaPerFile).Embeds,
                levels[file.Id]))
        ]);
    }

    private async Task<IEventStream<EncryptionRequestDocument>?> ApprovedAsync(IDocumentSession session, RoutedSender from,
        OutgoingMessage message, CancellationToken cancellationToken) =>
        message.Encryption is { } proof
            ? await session.FetchApprovedAsync(proof, from.Inbox.CharacterId, from.Inbox.NetworkId,
                request => request.ItemKind == EncryptedItemKind.Message && request.InboxId == from.Inbox.Id,
                timeProvider.GetUtcNow(), cancellationToken)
            : null;

    /// <summary>The attached files now above both the message's level and the level the player saw.</summary>
    private static Guid[] RaisedAttachments(IReadOnlyList<AttachedFile> attachments, int messageLevel,
        IReadOnlyList<ShownAttachmentLevel> shownLevels)
    {
        var shown = shownLevels.ToLookup(level => level.FileId, level => level.Level);
        return
        [
            .. attachments
                .Where(attachment => attachment.EffectiveLevel
                    > Math.Max(messageLevel, shown[attachment.Copy.SourceFileId].FirstOrDefault()))
                .Select(attachment => attachment.Copy.SourceFileId)
        ];
    }

    /// <summary>A known player request is answered from its first result, never sent again.</summary>
    private static async Task<MessageResult<MessageDocument>> KnownAsync(
        IQuerySession session,
        ClientRequestMatch match,
        SavedClientRequest? first,
        CancellationToken cancellationToken) =>
        match switch
        {
            ClientRequestMatch.Repeated when first is not null &&
                await session.LoadAsync<MessageDocument>(first.RecordId, cancellationToken) is { } sent =>
                MessageResults.Success(sent),
            ClientRequestMatch.Cancelled => MessageResults.Failure<MessageDocument>(MessageOutcome.RequestCancelled),
            _ => MessageResults.Failure<MessageDocument>(MessageOutcome.RequestIdInUse)
        };

    /// <summary>
    /// A repeated submission is not routed again, so it still returns the message when an inbox changed after the first
    /// one was sent.
    /// </summary>
    private static MessageResult<MessageDocument> Repeated(MessageDocument existing, OutgoingMessage message) =>
        existing.SenderInboxId == message.SenderInboxId &&
        HasSameRecipients(existing, message) &&
        existing.Title == message.Title &&
        existing.Body == message.Body &&
        existing.ReplyToMessageId == message.ReplyToMessageId
            ? MessageResults.Success(existing)
            : MessageResults.Failure<MessageDocument>(MessageOutcome.MessageIdInUse);

    private static bool Reached(MessageDocument source, Guid inboxId) =>
        source.Recipients.Any(recipient => recipient.InboxId == inboxId && recipient.IsDelivered);

    private static bool HasSameRecipients(MessageDocument existing, OutgoingMessage message) =>
        existing.Recipients.Select(recipient => recipient.InboxId)
            .SequenceEqual(message.ChosenInboxIds.Select(id => (Guid?)id));

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending message {MessageId} lost its commit on attempt {Attempt}; trying again.")]
    private partial void LogLostCommit(Guid messageId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending message {MessageId} lost its commit {Attempts} times in a row; giving up.")]
    private partial void LogGaveUp(Guid messageId, int attempts);
}
