using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Any other value of the story, such as its times or difficulty, makes the request invalid.</summary>
/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Byline">Who players see as the author.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StoryPlantRequest(
    [property: JsonRequired] Guid RequestId,
    string? Title,
    string? Body,
    string? Byline)
{
    public PlantedStoryDraft ToDraft() => new(Title, Body, Byline);
}
