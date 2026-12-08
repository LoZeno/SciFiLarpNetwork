namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>
/// Messages players send to typed addresses. Sending is fire and forget: the answer never tells whether an address
/// exists or was reached; only malformed addresses are refused.
/// </summary>
public interface IPlayerMessageService
{
    /// <summary>
    /// Sends a message. Sending the same <see cref="AddressedMessageDraft.MessageId"/> again with the same content returns
    /// the receipt already given and sends nothing new; with different content it reports
    /// <see cref="MessageOutcome.MessageIdInUse"/>.
    /// </summary>
    Task<MessageResult<SentMessageReceipt>> SendMessageAsync(AddressedMessageDraft draft,
        CancellationToken cancellationToken = default);
}
