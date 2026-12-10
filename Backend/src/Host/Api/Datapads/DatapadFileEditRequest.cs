using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="Version">The file version the edit is based on.</param>
/// <param name="ParentFolderId">The folder to place it in; omitted for the top of the datapad. A new one moves it.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadFileEditRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    Guid? ParentFolderId,
    string? Title,
    string? Body,
    [property: JsonRequired] int EncryptionLevel)
{
    public DatapadFileDefinition ToDefinition() => new(ParentFolderId, Title, Body, EncryptionLevel);
}
