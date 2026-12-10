using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

/// <param name="Version">The character version the change is based on; a stale version is rejected.</param>
/// <param name="ConditionId">The condition to assign or remove.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterConditionRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] Guid ConditionId);
