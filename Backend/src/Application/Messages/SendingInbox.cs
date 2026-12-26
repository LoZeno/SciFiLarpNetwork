namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The open inbox a checked draft would be sent from.</summary>
public sealed record SendingInbox(Guid InboxId);
