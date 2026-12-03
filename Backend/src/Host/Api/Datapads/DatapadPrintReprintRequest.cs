using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="PrintId">The earlier print whose copies are printed again.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadPrintReprintRequest([property: JsonRequired] Guid PrintId);
