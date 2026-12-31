using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A message in one view of an open inbox, as a hacker meets it now.</summary>
internal sealed class BreachMessageAccess
{
    public BreachMessageAccess(OpenNode open, InboxDocument inbox, MailboxEntryDocument entry, MessageDocument message)
    {
        var breach = open.Breach;
        var protection = new MessageLock(message.EncryptionLevel, entry.IsHidden, message.SentAtUtc, inbox.AllLevels());
        PlaceId = MailboxRules.PlaceId(entry.InboxId, entry.View, entry.MessageId);
        Node = open.Node;
        InboxVersion = inbox.Version;
        Entry = entry;
        Message = message;
        Level = protection.Level;
        IsOpen = protection.IsOpenTo(
            [
                .. breach.OpenedNodes.Where(opened => opened.NodeId == inbox.Id)
                    .Select(opened => Math.Max(opened.Version, opened.LevelRaisedVersion))
            ],
            [
                .. breach.OpenedItems.Where(opened => opened.IsHacked && opened.ItemId == PlaceId)
                    .Select(opened => new MessageHack(opened.Level, opened.NodeVersion))
            ]);
        IsDecodingDue = IsOpen && Level > 0 && !breach.DecodedItemIds.Contains(PlaceId);
    }

    public Guid PlaceId { get; }

    public ReachableNode Node { get; }

    public long InboxVersion { get; }

    public MailboxEntryDocument Entry { get; }

    public MessageDocument Message { get; }

    /// <summary>What protects the message now, and the level of its challenge while it is locked.</summary>
    public int Level { get; }

    public bool IsOpen { get; }

    /// <summary>Whether the hacker reads the open message for the first time after a challenge on the way to it.</summary>
    public bool IsDecodingDue { get; }
}
