using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>What a hacker copies to the chosen datapad.</summary>
/// <param name="RequestId">The client request id, so a request sent again makes no second copy.</param>
/// <param name="AttachmentId">The attachment to copy instead of the message that <paramref name="SourceId"/> is.</param>
public sealed record BreachCopyRequest(Guid RequestId, HackingTarget Source, Guid SourceId, Guid? AttachmentId = null);
