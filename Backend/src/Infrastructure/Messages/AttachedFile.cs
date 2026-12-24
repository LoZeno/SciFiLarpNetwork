using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <param name="Embeds">The pictures and videos the copied body places.</param>
internal sealed record AttachedFile(MessageAttachment Copy, IReadOnlyList<ContentMediaEmbed> Embeds);
