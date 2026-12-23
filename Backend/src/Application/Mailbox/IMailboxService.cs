using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>
/// Reads the mailbox of a <see cref="MessageOwner"/>'s inbox. Every request needs that inbox open, and otherwise answers
/// <see cref="MessageOutcome.NoSenderInbox"/>. A hidden message is gone from its view: reading it answers
/// <see cref="MessageOutcome.NotFound"/>.
/// </summary>
public interface IMailboxService
{
    Task<MessageResult<MailboxSummary>> GetMailboxAsync(MessageOwner owner, CancellationToken cancellationToken = default);

    /// <param name="pageNumber">1 for the newest page.</param>
    Task<MessageResult<MailboxPage<ReceivedMessageSummary>>> GetInboxAsync(MessageOwner owner, int pageNumber,
        CancellationToken cancellationToken = default);

    /// <param name="pageNumber">1 for the newest page.</param>
    Task<MessageResult<MailboxPage<SentMessageSummary>>> GetSentAsync(MessageOwner owner, int pageNumber,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a received message without marking it read.</summary>
    Task<MessageResult<ReceivedMessage>> GetReceivedMessageAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default);

    Task<MessageResult<SentMessage>> GetSentMessageAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default);
}
