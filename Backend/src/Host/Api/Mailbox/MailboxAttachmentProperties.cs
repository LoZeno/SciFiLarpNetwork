using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="BodyBlocks">The copy's body as players see it, pictures and videos included.</param>
public sealed record MailboxAttachmentProperties(
    Guid AttachmentId,
    string Title,
    IReadOnlyList<ContentBlockProperties> BodyBlocks);
