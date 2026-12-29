using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="DatapadId">Chosen by the client once per datapad, so a repeated request does not create it twice.</param>
/// <param name="AccessCode">Blank or omitted for a random code chosen by the server.</param>
/// <param name="IsReadWrite">Whether players may change the datapad; omitted for a read-only one.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadCreateRequest(
    [property: JsonRequired] Guid DatapadId,
    string? Name,
    string? Description,
    string? AccessCode,
    [property: JsonRequired] int HackingDifficulty,
    bool IsReadWrite = false)
{
    public DatapadDefinition ToDefinition() => new(Name, Description, AccessCode, HackingDifficulty, IsReadWrite);
}
