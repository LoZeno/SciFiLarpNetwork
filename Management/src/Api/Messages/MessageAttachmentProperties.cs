namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Body">The attached file's Markdown body as it was when the message was sent.</param>
internal sealed record MessageAttachmentProperties(Guid AttachmentId, string Title, string Body);
