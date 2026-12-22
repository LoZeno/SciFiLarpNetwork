using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="ParentFolderId">The folder to add it to; <see langword="null"/> for the top of the Storage.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageFileAddRequest(
    [property: JsonRequired] Guid RequestId,
    Guid? ParentFolderId,
    [Required(AllowEmptyStrings = true)] string Title,
    [Required(AllowEmptyStrings = true)] string Body)
{
    public NewStorageItem ToFile() => new(ParentFolderId, Title, Body);
}
