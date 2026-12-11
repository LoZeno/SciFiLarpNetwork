using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.AccessCards;

/// <param name="CharacterIds">The characters to print, in print order; a repeated identifier is printed once.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AccessCardsRequest([property: JsonRequired] IReadOnlyList<Guid> CharacterIds);
