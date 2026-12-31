using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Any other value of the story, such as its author or times, makes the request invalid.</summary>
/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Version">The story version the change is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BreachStoryChangeRequest(
    [property: JsonRequired] Guid RequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    string? Title,
    string? Body)
{
    public BreachStoryChange ToChange() => new(Version, Title, Body);
}
