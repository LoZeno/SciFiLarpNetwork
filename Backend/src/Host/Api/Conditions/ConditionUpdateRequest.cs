using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

/// <param name="Version">The condition version the edit is based on; a stale version is rejected.</param>
/// <param name="SampleCodes">Every code of the condition; a code left out is removed.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConditionUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    [Required] string Description,
    [Required] IReadOnlyList<string> SampleCodes);
