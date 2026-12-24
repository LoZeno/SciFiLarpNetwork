using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="Version">The story version the character was shown.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NewsStoryReadRequest([Range(1, long.MaxValue)][property: JsonRequired] long Version);
