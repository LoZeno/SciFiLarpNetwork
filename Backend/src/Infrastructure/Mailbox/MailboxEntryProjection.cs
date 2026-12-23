using JasperFx.Events;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>
/// A sent message makes an entry in its sender's Sent view and in the Inbox view of every inbox it reached. Each entry
/// then changes only through the mailbox stream of its own inbox.
/// </summary>
public partial class MailboxEntryProjection : MultiStreamProjection<MailboxEntryDocument, string>
{
    public MailboxEntryProjection()
    {
        Identities<MessageSent>(sent => [.. Entries(sent).Select(entry => entry.Id)]);
        Identity<MailboxMessageRead>(read => MailboxRules.EntryId(read.InboxId, MailboxView.Inbox, read.MessageId));
        Identity<MailboxMessageHidden>(hidden => MailboxRules.EntryId(hidden.InboxId, hidden.View, hidden.MessageId));
    }

    public override MailboxEntryDocument? Evolve(MailboxEntryDocument? snapshot, string id, IEvent e) =>
        e.Data switch
        {
            MessageSent sent when snapshot is null => Entries(sent).Single(entry => entry.Id == id),
            MailboxMessageRead when snapshot is not null => snapshot with { IsRead = true },
            MailboxMessageHidden when snapshot is not null => snapshot with { IsHidden = true },
            _ => snapshot
        };

    private static IEnumerable<MailboxEntryDocument> Entries(MessageSent sent) =>
    [
        New(sent, sent.SenderInboxId, MailboxView.Sent),
        .. sent.Recipients
            .Where(recipient => recipient.IsDelivered)
            .Select(recipient => New(sent, recipient.InboxId!.Value, MailboxView.Inbox))
    ];

    private static MailboxEntryDocument New(MessageSent sent, Guid inboxId, MailboxView view) =>
        new(MailboxRules.EntryId(inboxId, view, sent.MessageId), inboxId, view, sent.MessageId, sent.OccurredAtUtc,
            IsRead: view == MailboxView.Sent, IsHidden: false);
}
