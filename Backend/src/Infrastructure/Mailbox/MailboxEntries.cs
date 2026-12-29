using Marten;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

internal static class MailboxEntries
{
    extension(IQuerySession session)
    {
        public async Task<MailboxSummary> LoadSummaryAsync(Guid inboxId, CancellationToken cancellationToken) =>
            new(await session.CountUnreadAsync(inboxId, cancellationToken),
                await session.LoadInboxLevelAsync(inboxId, cancellationToken));

        public async Task<int> LoadInboxLevelAsync(Guid inboxId, CancellationToken cancellationToken) =>
            (await session.LoadAsync<InboxDocument>(inboxId, cancellationToken))?.ProtectionLevel ?? 0;

        private Task<int> CountUnreadAsync(Guid inboxId, CancellationToken cancellationToken) =>
            session.Query<MailboxEntryDocument>().CountAsync(
                entry => entry.InboxId == inboxId && entry.View == MailboxView.Inbox && !entry.IsRead && !entry.IsHidden,
                cancellationToken);

        /// <returns>The entry, or <see langword="null"/> when the message is not in the view or was hidden from it.</returns>
        public async Task<MailboxEntryDocument?> FindVisibleEntryAsync(Guid inboxId, MailboxView view, Guid messageId,
            CancellationToken cancellationToken) =>
            await session.LoadAsync<MailboxEntryDocument>(MailboxRules.EntryId(inboxId, view, messageId), cancellationToken)
                is { IsHidden: false } entry
                ? entry
                : null;
    }
}
