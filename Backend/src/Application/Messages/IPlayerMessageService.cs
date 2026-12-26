namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>
/// Messages players send. Sending is fire and forget: the answer never tells whether an address exists or was reached;
/// only malformed addresses are refused. Every request needs an open inbox of the owner on its network, and otherwise
/// answers <see cref="MessageOutcome.NoSenderInbox"/>. A reply to a message that never reached that inbox gets
/// <see cref="MessageOutcome.UnknownReplySource"/>.
/// </summary>
public interface IPlayerMessageService
{
    /// <summary>
    /// Sends a message. The request id is recognised before any recipient is resolved: the same id with the same draft
    /// returns the first receipt and sends nothing more; with another draft it answers
    /// <see cref="MessageOutcome.RequestIdInUse"/>, and after it was closed <see cref="MessageOutcome.RequestCancelled"/>.
    /// The server chooses the message identifier. A send with an encryption request uses it up, and every refusal leaves it as it
    /// was.
    /// </summary>
    Task<MessageResult<SentMessageReceipt>> SendMessageAsync(MessageOwner owner, Guid requestId, PlayerMessageDraft draft,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks a draft as a send would, without its recipients' existence, and stores nothing, so no helper works on a message
    /// that cannot be sent.
    /// </summary>
    Task<MessageResult<SendingInbox>> CheckDraftAsync(MessageOwner owner, PlayerMessageDraft draft,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a send whose answer never arrived: gives the message it sent, or makes sure a late copy of it is refused.
    /// </summary>
    Task<MessageResult<ClosedMessageRequest>> CloseSendRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default);
}
