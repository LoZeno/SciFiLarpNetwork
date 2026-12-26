namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The effective level of an attached file, the highest on its path, as the sender last saw it.</summary>
public sealed record ShownAttachmentLevel(Guid FileId, int Level);
