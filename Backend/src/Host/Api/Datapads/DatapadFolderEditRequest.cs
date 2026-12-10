using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="Version">The folder version the edit is based on.</param>
/// <param name="ParentFolderId">The folder to place it in; omitted for the top of the datapad. A new one moves it.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadFolderEditRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    Guid? ParentFolderId,
    string? Name,
    [property: JsonRequired] int EncryptionLevel)
{
    public DatapadFolderDefinition ToDefinition() => new(ParentFolderId, Name, EncryptionLevel);
}
