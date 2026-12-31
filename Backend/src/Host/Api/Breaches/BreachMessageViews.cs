using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>The addresses of the two views of a breached inbox.</summary>
internal static class BreachMessageViews
{
    public static string Segment(MailboxView view) => view == MailboxView.Inbox ? "inbox" : "sent";

    public static IEnumerable<SirenLink> Links(string nodePath) =>
    [
        new SirenLink { Rel = [SirenRelations.BreachInbox], Href = $"{nodePath}/messages/{Segment(MailboxView.Inbox)}" },
        new SirenLink { Rel = [SirenRelations.BreachSent], Href = $"{nodePath}/messages/{Segment(MailboxView.Sent)}" }
    ];
}
