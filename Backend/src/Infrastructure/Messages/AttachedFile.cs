using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <param name="Embeds">The pictures and videos the copied body places.</param>
/// <param name="EffectiveLevel">The highest level on the file's path in the Storage now.</param>
internal sealed record AttachedFile(MessageAttachment Copy, IReadOnlyList<ContentMediaEmbed> Embeds,
    int EffectiveLevel);
