using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="Version">The version of the deleted folder or file.</param>
/// <param name="ConfirmedLevel">The lower effective level the administrator agreed to; omitted when none was shown.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadRestoreRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    int? ConfirmedLevel);
