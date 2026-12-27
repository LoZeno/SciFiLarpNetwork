using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;

/// <summary>A target the character cannot try before <paramref name="UntilUtc"/>.</summary>
public sealed record TargetCooldown(HackingTarget Target, Guid TargetId, DateTimeOffset UntilUtc);
