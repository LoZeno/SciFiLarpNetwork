using System.Globalization;
using Marten;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Tells who is on the other side of a message in a breached inbox, by address only: the sender of a received one, the
/// recipients of a sent one. A received message says nothing of its other recipients.
/// </summary>
internal sealed class BreachMessageParties(TimeProvider timeProvider)
{
    private const int NamedRecipients = 3;

    /// <returns>The addresses of each message, by its place.</returns>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> AddressesAsync(IQuerySession session,
        IReadOnlyList<BreachMessageAccess> messages, CancellationToken cancellationToken)
    {
        var senders = await MessageInboxes.LoadAsync(session,
            messages.Where(IsReceived).Select(message => message.Message.SenderInboxId), cancellationToken);
        return messages.ToDictionary(message => message.PlaceId, AddressesOf);

        IReadOnlyList<string> AddressesOf(BreachMessageAccess message) =>
            IsReceived(message)
                ? [senders.AddressAndName(message.Message.SenderInboxId).Address]
                : [.. message.Message.Recipients.Select(recipient => recipient.Address)];
    }

    /// <summary>
    /// Names the message for the records of the breach by its inbox, its other side and its time, and never by its title.
    /// </summary>
    public async Task<BreachedItem> DescribeAsync(IQuerySession session, BreachMessageAccess message,
        CancellationToken cancellationToken)
    {
        var addresses = (await AddressesAsync(session, [message], cancellationToken))[message.PlaceId];
        var others = string.Join(", ", addresses.Take(NamedRecipients));
        var more = addresses.Count > NamedRecipients ? $" +{addresses.Count - NamedRecipients}" : "";
        var arrow = IsReceived(message) ? "←" : "→";
        var sentAt = TimeZoneInfo.ConvertTime(message.Message.SentAtUtc, timeProvider.LocalTimeZone)
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var name = $"{arrow} {others}{more} · {sentAt}";
        return new BreachedItem(HackingTarget.Message, message.PlaceId, message.Node.NodeId, message.Node.Label, name,
            $"{message.Node.TargetName} {name}", message.Message.EncryptionLevel);
    }

    private static bool IsReceived(BreachMessageAccess message) => message.Entry.View == MailboxView.Inbox;
}
