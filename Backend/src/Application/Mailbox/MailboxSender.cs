namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>
/// The sender of a received message, only as its inbox is called now. Players never learn the sender's character name,
/// so a character keeps a separate name in each network.
/// </summary>
/// <param name="InboxName">The inbox name, which <b>Add to contacts</b> offers as the contact's name.</param>
public sealed record MailboxSender(string Address, string InboxName);
