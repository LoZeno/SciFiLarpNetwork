using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="FileId">Chosen by the client once per file, so a repeated request does not add it twice.</param>
/// <param name="ParentFolderId">The folder to place it in; omitted for the top of the datapad.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadFileCreateRequest(
    [property: JsonRequired] Guid FileId,
    Guid? ParentFolderId,
    string? Title,
    string? Body,
    [property: JsonRequired] int EncryptionLevel)
{
    public DatapadFileDefinition ToDefinition() => new(ParentFolderId, Title, Body, EncryptionLevel);
}
