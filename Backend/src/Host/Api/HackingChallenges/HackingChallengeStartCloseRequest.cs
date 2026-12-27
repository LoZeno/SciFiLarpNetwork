using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <param name="RequestId">The client request id of the start whose answer was lost.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingChallengeStartCloseRequest([property: JsonRequired] Guid RequestId);
