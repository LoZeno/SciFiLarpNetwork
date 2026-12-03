using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="CopyIds">The copies to print again, in print order.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadReprintRequest([property: JsonRequired] IReadOnlyList<Guid> CopyIds);
