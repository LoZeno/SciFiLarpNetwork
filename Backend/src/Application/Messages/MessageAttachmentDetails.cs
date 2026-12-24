namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>An attached file's copy, as the message keeps it, for readers and administrators to read.</summary>
/// <param name="Body">The Markdown body as it was when the message was sent; its media is in the message's media.</param>
public sealed record MessageAttachmentDetails(Guid AttachmentId, string Title, string Body);
