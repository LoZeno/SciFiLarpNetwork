using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <param name="RequestId">The client request id; the same one again returns the first challenge.</param>
/// <param name="PlugCode">The code of a hacking plug; blank for none.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingChallengeStartRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] HackingTarget Target,
    [property: JsonRequired] Guid TargetId,
    string? PlugCode);
