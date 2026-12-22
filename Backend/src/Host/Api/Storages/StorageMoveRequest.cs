using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Version">The version of the folder or file the player saw; a stale version is rejected.</param>
/// <param name="ParentFolderId">The folder to move into; <see langword="null"/> for the top of the Storage.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageMoveRequest(
    [property: JsonRequired] Guid RequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    Guid? ParentFolderId);
