using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>What a character asks to break into. The server finds out everything else itself.</summary>
/// <param name="RequestId">The client request id; the same one again returns the first challenge.</param>
/// <param name="PlugCode">The code of a plug as the player typed it; blank for none.</param>
public sealed record ChallengeStart(Guid RequestId, HackingTarget Target, Guid TargetId, string? PlugCode = null);
