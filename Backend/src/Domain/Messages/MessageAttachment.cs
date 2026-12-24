namespace SciFiLarpNetwork.Backend.Domain.Messages;

/// <summary>
/// The copy of a Storage file a message carries, made when the message was sent: later edits or removal of the file
/// change nothing.
/// </summary>
/// <param name="AttachmentId">The copy's own identifier, which <b>Save to Storage</b> records as its source.</param>
/// <param name="SourceFileId">
/// The Storage file the copy was made from, kept as a record of where it came from. A repeated send is recognised by its
/// client request id and content, not by this.
/// </param>
/// <param name="Body">The file's Markdown body exactly as it was.</param>
public sealed record MessageAttachment(Guid AttachmentId, Guid SourceFileId, string Title, string Body);
