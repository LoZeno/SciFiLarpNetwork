using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>One page of a view of an open inbox, newest first.</summary>
/// <param name="Label">The address the hacker saw in the list of nodes.</param>
/// <param name="TotalCount">How many messages the view holds, hidden ones included.</param>
public sealed record BreachMessagePage(
    Guid NodeId,
    string Label,
    MailboxView View,
    IReadOnlyList<BreachMessage> Messages,
    int PageNumber,
    int PageCount,
    long TotalCount);
