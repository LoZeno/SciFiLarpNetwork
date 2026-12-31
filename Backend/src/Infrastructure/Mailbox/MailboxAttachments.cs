using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

internal static class MailboxAttachments
{
    extension(IContentBlockService contentBlocks)
    {
        public async Task<IReadOnlyList<MailboxAttachment>> BuildAttachmentsAsync(MessageDocument message,
            CancellationToken cancellationToken)
        {
            var attachments = new List<MailboxAttachment>();
            foreach (var attachment in message.AttachmentList)
            {
                attachments.Add(new MailboxAttachment(attachment.AttachmentId, attachment.Title,
                    await contentBlocks.BuildAsync(attachment.Body, cancellationToken)));
            }

            return attachments;
        }
    }
}
