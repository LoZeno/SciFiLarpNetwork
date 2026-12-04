using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <param name="Copies">1 to 50; replaces the copies of a subject already on the list.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventPrintEntryRequest(
    [property: JsonRequired] CopySubjectKind Kind,
    [property: JsonRequired] Guid SubjectId,
    [property: JsonRequired] int Copies);
