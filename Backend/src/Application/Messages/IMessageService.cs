namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>Messages between inboxes, as administrators inspect and send them.</summary>
public interface IMessageService
{
    /// <summary>Lists messages without their bodies, newest first.</summary>
    Task<MessagePage> GetMessagesAsync(MessageQuery query, CancellationToken cancellationToken = default);

    /// <summary>Returns the message with its body and records that the current account opened it.</summary>
    Task<MessageResult<MessageDetails>> OpenMessageAsync(Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells which recipients a message sent now would not reach, and why. It changes nothing. Like a send, it needs 1 to
    /// <see cref="Domain.Messages.MessageTexts.MaximumRecipients"/> distinct recipients, or reports <see cref="MessageOutcome.NoRecipients"/>
    /// or <see cref="MessageOutcome.TooManyRecipients"/>.
    /// </summary>
    Task<MessageResult<DeliveryReport>> CheckDeliveryAsync(DeliveryCheck check, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a message. Recipients it does not reach are kept and marked as not delivered; the others still get it.
    /// Sending the same <see cref="MessageDraft.MessageId"/> again with the same content returns the message already
    /// sent and sends nothing new; with different content it reports <see cref="MessageOutcome.MessageIdInUse"/>.
    /// </summary>
    Task<MessageResult<MessageDetails>> SendMessageAsync(MessageDraft draft, CancellationToken cancellationToken = default);
}
