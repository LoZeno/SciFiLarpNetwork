using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <param name="Part">The file of the group, from 1 to the group's part count.</param>
/// <param name="Fingerprint">The group's fingerprint from the print list the client shows.</param>
/// <param name="RunId">The print run, chosen by the client; sending the same part of the same run again returns the
/// copies already made. Omitted for a preview.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventPrintPartRequest(
    [property: JsonRequired] EventPrintGroup Group,
    [property: JsonRequired] int Part,
    [property: JsonRequired] string Fingerprint,
    Guid? RunId);
