using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <param name="Networks">Every network the sender's character has, inboxes not counted.</param>
internal sealed record RoutedSender(InboxDocument Inbox, IReadOnlySet<Guid> Networks);
