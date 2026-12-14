using JasperFx.Events;
using Marten;
using Marten.Exceptions;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Sends messages for administrators and players. A message is its own stream, started with the identifier the client
/// chose, so a repeated submission collides with the message already sent instead of sending it twice. Delivery is
/// decided once, here, by <see cref="MessageRouting"/>; an inbox created or reopened later never gets the message. A
/// send that places media tells the media through <see cref="MediaReferences"/>.
/// </summary>
internal sealed partial class MessageSending(
    AttributedSessionFactory sessions,
    MediaReferences mediaReferences,
    TimeProvider timeProvider,
    ILogger<MessageSending> logger)
{
    /// <summary>
    /// Each lost commit means another change was saved. Only one of several sends placing the same media item at the
    /// same moment commits each round, so a send can lose once for every other such send; five tries cover the few
    /// administrators of an event. Beyond that the send fails with an error instead of looping without end.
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
        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<MessageDocument>(message.MessageId, cancellationToken) is { } existing)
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

        if (message.ReplyMustHaveReachedSender && source is not null && !Reached(source, from.Inbox.Id))
        {
            return MessageResults.Failure<MessageDocument>(MessageOutcome.UnknownReplySource);
        }

        var recipients = message.IsAddressed
            ? MessageResults.Success(await routing.AddressesAsync(from, message.RecipientAddresses, cancellationToken))
            : await routing.InboxesAsync(from, message.RecipientInboxIds, cancellationToken);
        if (recipients.Value is not { } to)
        {
            return MessageResults.Recast<IReadOnlyList<RoutedRecipient>, MessageDocument>(recipients);
        }

        if (BodyOutcomes.Map(await mediaReferences.PlaceAsync(session, MediaOrigin.Messages, message.MessageId,
                body.Embeds, [], cancellationToken)) is { } refused)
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
            body.MediaIds,
            timeProvider.GetUtcNow()));
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return null;
            }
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
        message.IsAddressed
            ? existing.Recipients.Select(recipient => recipient.Address.ToLowerInvariant())
                .SequenceEqual(message.RecipientAddresses.Select(address => address.ToLowerInvariant()))
            : existing.Recipients.Select(recipient => recipient.InboxId)
                .SequenceEqual(message.RecipientInboxIds.Select(id => (Guid?)id));

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending message {MessageId} lost its commit on attempt {Attempt}; trying again.")]
    private partial void LogLostCommit(Guid messageId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending message {MessageId} lost its commit {Attempts} times in a row; giving up.")]
    private partial void LogGaveUp(Guid messageId, int attempts);
}
