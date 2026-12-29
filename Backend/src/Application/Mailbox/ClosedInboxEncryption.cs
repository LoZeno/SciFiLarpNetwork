namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="Encrypted">Whether the closed request had saved the level; if not, it never will.</param>
public sealed record ClosedInboxEncryption(bool Encrypted);
