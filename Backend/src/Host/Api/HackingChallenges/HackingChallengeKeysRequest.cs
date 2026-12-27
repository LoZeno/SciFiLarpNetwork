using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <param name="FirstKey">The number of the first key in <paramref name="Keys"/>; a challenge starts at 1.</param>
/// <param name="Keys">The keys in the order the player pressed them.</param>
/// <param name="NoneLeft">The time is over and the player has no more keys to send.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingChallengeKeysRequest(
    [property: JsonRequired] int FirstKey,
    [property: JsonRequired] string Keys,
    bool NoneLeft = false);
