using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="Version">The version of the folder or file the removal is based on.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadVersionRequest([Range(1, long.MaxValue)][property: JsonRequired] long Version);
