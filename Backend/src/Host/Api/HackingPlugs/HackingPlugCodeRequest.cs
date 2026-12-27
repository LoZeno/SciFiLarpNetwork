using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <param name="Version">The plug version the administrator saw; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingPlugCodeRequest([Range(1, long.MaxValue)][property: JsonRequired] long Version);
