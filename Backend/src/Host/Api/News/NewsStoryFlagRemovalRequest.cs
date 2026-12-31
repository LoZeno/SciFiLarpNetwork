using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.News;

/// <param name="Version">The story version the administrator saw; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NewsStoryFlagRemovalRequest([Range(1, long.MaxValue)][property: JsonRequired] long Version);
