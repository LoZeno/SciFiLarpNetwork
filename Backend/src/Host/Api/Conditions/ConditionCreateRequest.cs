using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConditionCreateRequest(
    [Required] string Name,
    [Required] string Description,
    [Required] IReadOnlyList<string> SampleCodes);
