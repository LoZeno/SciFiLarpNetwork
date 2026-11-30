using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Role">The type's role, which can never change afterwards.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceTypeCreateRequest([Required] string Name, [property: JsonRequired] SubstanceRole Role);
