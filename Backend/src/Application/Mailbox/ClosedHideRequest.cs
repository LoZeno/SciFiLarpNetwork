namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="Hid">Whether the closed request had hidden the message; if not, it never will.</param>
public sealed record ClosedHideRequest(bool Hid);
