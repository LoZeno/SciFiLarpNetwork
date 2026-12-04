using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventPrintEntryRemoveRequest(
    [property: JsonRequired] CopySubjectKind Kind,
    [property: JsonRequired] Guid SubjectId);
