using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="Version">The version of the datapad's details the edit is based on.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    string? Name,
    string? Description,
    string? AccessCode,
    [property: JsonRequired] int HackingDifficulty,
    [property: JsonRequired] bool IsReadWrite)
{
    public DatapadDefinition ToDefinition() => new(Name, Description, AccessCode, HackingDifficulty, IsReadWrite);
}
