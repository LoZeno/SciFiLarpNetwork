namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The answer to closing the client request id of a send.</summary>
/// <param name="FirstResult">The message that request sent, or <see langword="null"/> when it sent none and now never will.</param>
public sealed record ClosedMessageRequest(SentMessageReceipt? FirstResult);
