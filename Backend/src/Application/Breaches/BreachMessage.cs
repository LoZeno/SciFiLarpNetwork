using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>A message in one view of an open inbox, as a hacker finds it in the list (WEBFORM-12).</summary>
/// <param name="PlaceId">The message in this view of this inbox. The same message elsewhere has another one.</param>
/// <param name="Title"><see langword="null"/> while the message is locked.</param>
/// <param name="Addresses">The sender's address in the Inbox view, the recipients' addresses in the Sent view.</param>
/// <param name="IsHidden">Whether the inbox's owner hid the message from this view.</param>
/// <param name="IsLocked">Whether the message opens only with a won challenge at <paramref name="Level"/>.</param>
public sealed record BreachMessage(
    Guid PlaceId,
    MailboxView View,
    string? Title,
    IReadOnlyList<string> Addresses,
    DateTimeOffset SentAtUtc,
    bool IsHidden,
    bool IsLocked,
    int Level);
