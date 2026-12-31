using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The messages of open inboxes: a hacker can copy the text of one, or one of its attachments, and load the pictures and
/// videos of both.
/// </summary>
internal sealed class BreachInboxMessages(BreachMessageReader messages, BreachMessageParties parties)
    : IBreachCopySource, IBreachMediaSource
{
    public HackingTarget Kind => HackingTarget.Message;

    public async Task<BreachCopy?> FindAsync(IQuerySession session, OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken)
    {
        if (await messages.FindAsync(session, breach, request.SourceId, cancellationToken) is not { IsOpen: true } access)
        {
            return null;
        }

        var item = await parties.DescribeAsync(session, access, cancellationToken);
        if (request.AttachmentId is not { } attachmentId)
        {
            return new BreachCopy(access.Message.Title, access.Message.Body, item);
        }

        return access.Message.AttachmentList.FirstOrDefault(attached => attached.AttachmentId == attachmentId) is { } attachment
            ? new BreachCopy(attachment.Title, attachment.Body, item, attachment.Title)
            : null;
    }

    public async Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId,
        CancellationToken cancellationToken) =>
        (await messages.ListWithMediaAsync(session, breach, mediaId, cancellationToken)).Any(message => message.IsOpen);
}
