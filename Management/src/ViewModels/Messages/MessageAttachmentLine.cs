using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>An attachment of the shown message, read-only, with its body as players see it.</summary>
public sealed record MessageAttachmentLine(string Title, IReadOnlyList<ContentBlock> Preview);
