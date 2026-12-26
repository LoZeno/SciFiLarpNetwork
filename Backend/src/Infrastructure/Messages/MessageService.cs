using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>Messages as administrators list, open, check, and send them; sending is <see cref="MessageSending"/>.</summary>
internal sealed class MessageService(
    AttributedSessionFactory sessions,
    MessageSending sending,
    TimeProvider timeProvider)
    : IMessageService
{
    public async Task<MessagePage> GetMessagesAsync(MessageQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<MessageDocument> messages = session.Query<MessageDocument>();
        if (query.CharacterId is { } characterId)
        {
            messages = messages.Where(message => message.DeliveredCharacterIds.Contains(characterId));
        }

        if (query.InboxId is { } inboxId)
        {
            messages = messages.Where(message => message.DeliveredInboxIds.Contains(inboxId));
        }

        if (query.OnlyUndelivered)
        {
            messages = messages.Where(message => message.HasUndelivered);
        }

        var page = await messages
            .OrderByDescending(message => message.SentAtUtc)
            .ThenByDescending(message => message.Id)
            .ToExistingPageAsync(query.PageNumber, MessageQuery.PageSize, cancellationToken);
        var inboxes = await MessageInboxes.LoadAsync(session, page.Select(message => message.SenderInboxId), cancellationToken);
        return new MessagePage(
            page.Select(message => new MessageSummary(
                    message.Id,
                    inboxes.Describe(message.SenderInboxId, message.SenderCharacterId),
                    message.Recipients.Length,
                    message.Recipients.Count(recipient => !recipient.IsDelivered),
                    message.Title,
                    message.SentAtUtc,
                    message.ReplyToMessageId))
                .ToArray(),
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<MessageResult<MessageDetails>> OpenMessageAsync(Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<MessageDocument>(messageId, cancellationToken) is not { } message)
        {
            return MessageResults.Failure<MessageDetails>(MessageOutcome.NotFound);
        }

        // The opening is history of its own: nothing decides on it, so it is appended without a version check.
        session.Events.Append(messageId, new MessageOpened(messageId, timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return MessageResults.Success(await ToDetailsAsync(session, message, cancellationToken));
    }

    public async Task<MessageResult<DeliveryReport>> CheckDeliveryAsync(DeliveryCheck check,
        CancellationToken cancellationToken = default)
    {
        if (MessageDraftValidator.Validate(check) is { } invalid)
        {
            return MessageResults.Failure<DeliveryReport>(invalid);
        }

        await using var session = sessions.QuerySession();
        var routing = await MessageRouting.StartAsync(session, cancellationToken);
        var sender = await routing.SenderAsync(check.SenderInboxId, cancellationToken);
        if (sender.Value is not { } from)
        {
            return MessageResults.Recast<RoutedSender, DeliveryReport>(sender);
        }

        var inboxIds = check.DistinctRecipientInboxIds;
        var recipients = await routing.InboxesAsync(from, inboxIds, cancellationToken);
        return recipients.Value is { } to
            ? MessageResults.Success(new DeliveryReport(
                [.. to.Select((recipient, index) => new RecipientCheck(inboxIds[index], recipient.Delivery))]))
            : MessageResults.Recast<IReadOnlyList<RoutedRecipient>, DeliveryReport>(recipients);
    }

    public async Task<MessageResult<MessageDetails>> SendMessageAsync(MessageDraft draft,
        CancellationToken cancellationToken = default)
    {
        if (MessageDraftValidator.Validate(draft) is { } invalid)
        {
            return MessageResults.Failure<MessageDetails>(invalid);
        }

        var sent = await sending.SendAsync(
            new OutgoingMessage(draft.MessageId, draft.SenderInboxId, draft.DistinctRecipientInboxIds, [],
                draft.Title!.Trim(), draft.Body!, draft.ReplyToMessageId),
            cancellationToken);
        if (sent.Value is not { } message)
        {
            return MessageResults.Recast<MessageDocument, MessageDetails>(sent);
        }

        await using var session = sessions.QuerySession();
        return MessageResults.Success(await ToDetailsAsync(session, message, cancellationToken));
    }

    private static async Task<MessageDetails> ToDetailsAsync(
        IQuerySession session,
        MessageDocument message,
        CancellationToken cancellationToken)
    {
        var inboxes = await MessageInboxes.LoadAsync(session, [message.SenderInboxId, .. message.DeliveredInboxIds],
            cancellationToken);
        var source = message.ReplyToMessageId is { } sourceId
            ? await session.LoadAsync<MessageDocument>(sourceId, cancellationToken)
            : null;
        var media = message.MediaIds.Length == 0
            ? []
            : (await session.LoadManyAsync<MediaDocument>(cancellationToken, message.MediaIds)).ToDictionary(item => item.Id);
        var administrators = await AdministratorNames.LoadAsync(
            session, [message.SentBy, .. media.Values.Select(item => item.UploadedBy)], cancellationToken);
        // A player's send records the signed-in character as its actor (see PlayerMessageService).
        var sentByPlayer = message.SentBy == message.SenderCharacterId.ToString("D");
        return new MessageDetails(
            message.Id,
            inboxes.Describe(message.SenderInboxId, message.SenderCharacterId),
            [
                .. message.Recipients.Select(recipient => new MessageRecipientDetails(
                    recipient.Address,
                    recipient.IsDelivered,
                    recipient.IsDelivered ? inboxes.Describe(recipient.InboxId!.Value, recipient.CharacterId!.Value) : null))
            ],
            message.Title,
            message.Body,
            message.SentAtUtc,
            sentByPlayer ? null : administrators.Describe(message.SentBy),
            source is null ? null : new MessageReference(source.Id, source.Title),
            [.. message.MediaIds.Where(media.ContainsKey).Select(id => media[id].ToSummary(administrators))],
            sentByPlayer,
            [
                .. message.AttachmentList.Select(attachment =>
                    new MessageAttachmentDetails(attachment.AttachmentId, attachment.Title, attachment.Body))
            ],
            message.EncryptionLevel);
    }
}
