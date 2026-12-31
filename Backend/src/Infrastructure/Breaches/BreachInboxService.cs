using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachInboxService(
    AttributedSessionFactory sessions,
    BreachMessageReader messages,
    BreachMessageParties parties,
    BreachItemOpenings openings,
    IContentBlockService contentBlocks) : IBreachInboxService
{
    public async Task<BreachContentResult<BreachMessagePage>> GetPageAsync(OpenBreach breach, Guid nodeId, MailboxView view,
        int pageNumber = 1, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var (refusal, page) = await messages.FindPageAsync(session, breach, nodeId, view, pageNumber, cancellationToken);
        if (page is null)
        {
            return new BreachContentResult<BreachMessagePage>(refusal);
        }

        var addresses = await parties.AddressesAsync(session, page.Messages, cancellationToken);
        return new BreachContentResult<BreachMessagePage>(null, new BreachMessagePage(nodeId, page.Node.Label, view,
            [.. page.Messages.Select(message => Summarize(message, addresses[message.PlaceId]))],
            page.PageNumber, page.PageCount, page.TotalCount));
    }

    public Task<BreachContentResult<BreachMessageDetails>> OpenMessageAsync(OpenBreach breach, Guid nodeId, Guid placeId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryOpenMessageAsync(breach, nodeId, placeId, cancellationToken));

    public Task<BreachNodeRefusal?> MarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid placeId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryMarkDecodedAsync(breach, nodeId, placeId, cancellationToken));

    private async Task<BreachContentResult<BreachMessageDetails>> TryOpenMessageAsync(OpenBreach breach, Guid nodeId,
        Guid placeId, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        var (refusal, access) = await messages.FindAsync(session, breach, nodeId, placeId, cancellationToken);
        if (access is not { IsOpen: true })
        {
            return new BreachContentResult<BreachMessageDetails>(refusal ?? BreachNodeRefusal.MessageLocked);
        }

        var item = await parties.DescribeAsync(session, access, cancellationToken);
        if (!await openings.TryAppendReadAsync(session, breach, item, access.InboxVersion, cancellationToken))
        {
            return new BreachContentResult<BreachMessageDetails>(BreachNodeRefusal.BreachEnded);
        }

        await session.SaveChangesAsync(cancellationToken);
        var message = access.Message;
        var addresses = await parties.AddressesAsync(session, [access], cancellationToken);
        return new BreachContentResult<BreachMessageDetails>(null, new BreachMessageDetails(nodeId, placeId,
            access.Entry.View, message.Title, addresses[placeId], message.SentAtUtc, access.Entry.IsHidden,
            await contentBlocks.BuildAsync(message.Body, cancellationToken),
            await contentBlocks.BuildAttachmentsAsync(message, cancellationToken), access.IsDecodingDue));
    }

    private async Task<BreachNodeRefusal?> TryMarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid placeId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        var (refusal, access) = await messages.FindAsync(session, breach, nodeId, placeId, cancellationToken);
        if (access is not { IsOpen: true })
        {
            return refusal ?? BreachNodeRefusal.MessageLocked;
        }

        if (access.IsDecodingDue && !await openings.TryAppendDecodedAsync(session, breach, placeId, cancellationToken))
        {
            return BreachNodeRefusal.BreachEnded;
        }

        await session.SaveChangesAsync(cancellationToken);
        return null;
    }

    private static BreachMessage Summarize(BreachMessageAccess message, IReadOnlyList<string> addresses) =>
        new(message.PlaceId, message.Entry.View, message.IsOpen ? message.Message.Title : null, addresses,
            message.Message.SentAtUtc, message.Entry.IsHidden, !message.IsOpen, message.Level);
}
