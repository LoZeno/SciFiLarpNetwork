using Marten;
using Marten.Pagination;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>Reads the messages of the inboxes a hacker has open, in the session of the caller's own work.</summary>
internal sealed class BreachMessageReader(BreachNodeReader nodes)
{
    /// <returns>A page of the view, newest first and with what its owner hid, or else why the inbox is not open.</returns>
    public async Task<(BreachNodeRefusal? Refusal, BreachMessageAccessPage? Page)> FindPageAsync(IQuerySession session,
        OpenBreach breach, Guid nodeId, MailboxView view, int pageNumber, CancellationToken cancellationToken)
    {
        var (refusal, open) = await nodes.FindOpenAsync(session, breach, nodeId, BreachNodeKind.Inbox, cancellationToken);
        if (open is null)
        {
            return (refusal, null);
        }

        var entries = await session.Query<MailboxEntryDocument>()
            .Where(entry => entry.InboxId == nodeId && entry.View == view)
            .OrderByDescending(entry => entry.SentAtUtc)
            .ThenByDescending(entry => entry.MessageId)
            .ToExistingPageAsync(pageNumber, MailboxRules.PageSize, cancellationToken);
        return (null, new BreachMessageAccessPage(open.Node, await MeetAsync(session, [open], [.. entries], cancellationToken),
            (int)entries.PageNumber, Math.Max(1, (int)entries.PageCount), entries.TotalItemCount));
    }

    /// <returns>The message when its inbox is open, whether or not it is locked itself, or else why it is not found.</returns>
    public async Task<(BreachNodeRefusal? Refusal, BreachMessageAccess? Access)> FindAsync(IQuerySession session,
        OpenBreach breach, Guid nodeId, Guid placeId, CancellationToken cancellationToken)
    {
        var (refusal, open) = await nodes.FindOpenAsync(session, breach, nodeId, BreachNodeKind.Inbox, cancellationToken);
        return open is null ? (refusal, null)
            : await FindInAsync(session, [open], placeId, cancellationToken) is { } access ? (null, access)
            : (BreachNodeRefusal.MessageNotFound, null);
    }

    /// <returns>The message when one of the open inboxes shows it; <see langword="null"/> when none does.</returns>
    public async Task<BreachMessageAccess?> FindAsync(IQuerySession session, OpenBreach breach, Guid placeId,
        CancellationToken cancellationToken) =>
        await FindInAsync(session, await nodes.ListOpenAsync(session, breach, BreachNodeKind.Inbox, cancellationToken),
            placeId, cancellationToken);

    /// <returns>Every place in the open inboxes of the messages that use the library media, also of locked ones.</returns>
    public async Task<IReadOnlyList<BreachMessageAccess>> ListWithMediaAsync(IQuerySession session, OpenBreach breach,
        Guid mediaId, CancellationToken cancellationToken)
    {
        var openInboxes = await nodes.ListOpenAsync(session, breach, BreachNodeKind.Inbox, cancellationToken);
        if (openInboxes.Count == 0)
        {
            return [];
        }

        var places = await ListPlacesAsync(session, openInboxes, cancellationToken);
        Guid[] shownIds = [.. places.Select(place => place.MessageId).Distinct()];
        var messageIds = await session.Query<MessageDocument>()
            .Where(message => message.Id.IsOneOf(shownIds) && message.MediaIds.Contains(mediaId))
            .Select(message => message.Id)
            .ToListAsync(cancellationToken);
        string[] entryIds = [.. places.Where(place => messageIds.Contains(place.MessageId)).Select(place => place.Id)];
        return entryIds.Length == 0
            ? []
            : await MeetAsync(session, openInboxes,
                await session.LoadManyAsync<MailboxEntryDocument>(cancellationToken, entryIds), cancellationToken);
    }

    private static async Task<BreachMessageAccess?> FindInAsync(IQuerySession session, IReadOnlyList<OpenNode> openInboxes,
        Guid placeId, CancellationToken cancellationToken)
    {
        if (openInboxes.Count == 0)
        {
            return null;
        }

        var places = await ListPlacesAsync(session, openInboxes, cancellationToken);
        return places.FirstOrDefault(place => MailboxRules.PlaceId(place.InboxId, place.View, place.MessageId) == placeId)
            is { } found
            && await session.LoadAsync<MailboxEntryDocument>(found.Id, cancellationToken) is { } entry
            ? (await MeetAsync(session, openInboxes, [entry], cancellationToken)).Single()
            : null;
    }

    /// <returns>Where every message of the open inboxes is, without the rest of its entry.</returns>
    private static async Task<IReadOnlyList<MessagePlace>> ListPlacesAsync(IQuerySession session,
        IReadOnlyList<OpenNode> openInboxes, CancellationToken cancellationToken)
    {
        Guid[] inboxIds = [.. openInboxes.Select(open => open.Node.NodeId)];
        return await session.Query<MailboxEntryDocument>()
            .Where(entry => entry.InboxId.IsOneOf(inboxIds))
            .Select(entry => new MessagePlace(entry.Id, entry.InboxId, entry.View, entry.MessageId))
            .ToListAsync(cancellationToken);
    }

    /// <returns>The entries, which are all in the open inboxes, in the order given.</returns>
    private static async Task<IReadOnlyList<BreachMessageAccess>> MeetAsync(IQuerySession session,
        IReadOnlyList<OpenNode> openInboxes, IReadOnlyList<MailboxEntryDocument> entries, CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            return [];
        }

        var openById = openInboxes.ToDictionary(open => open.Node.NodeId);
        Guid[] inboxIds = [.. entries.Select(entry => entry.InboxId).Distinct()];
        Guid[] messageIds = [.. entries.Select(entry => entry.MessageId).Distinct()];
        var inboxes = (await session.LoadManyAsync<InboxDocument>(cancellationToken, inboxIds))
            .ToDictionary(inbox => inbox.Id);
        var messages = (await session.LoadManyAsync<MessageDocument>(cancellationToken, messageIds))
            .ToDictionary(message => message.Id);
        return
        [
            .. entries.Select(entry => new BreachMessageAccess(openById[entry.InboxId], inboxes[entry.InboxId], entry,
                messages[entry.MessageId]))
        ];
    }
}
