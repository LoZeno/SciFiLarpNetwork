using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="FolderId">Chosen by the client once per folder, so a repeated request does not add it twice.</param>
/// <param name="ParentFolderId">The folder to place it in; omitted for the top of the datapad.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadFolderCreateRequest(
    [property: JsonRequired] Guid FolderId,
    Guid? ParentFolderId,
    string? Name,
    [property: JsonRequired] int EncryptionLevel)
{
    public DatapadFolderDefinition ToDefinition() => new(ParentFolderId, Name, EncryptionLevel);
}
