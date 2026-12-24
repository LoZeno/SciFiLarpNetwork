using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>An attached file's copy as the message keeps it, never the Storage file it came from.</summary>
/// <param name="BodyBlocks">The body as players see it, pictures and videos included.</param>
public sealed record MailboxAttachment(Guid AttachmentId, string Title, IReadOnlyList<ContentBlock> BodyBlocks);
