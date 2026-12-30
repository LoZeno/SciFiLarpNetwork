using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="ParentFolderId">The encrypted folder to move the item into.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageMoveEncryptionRequest([property: JsonRequired] Guid ParentFolderId);
