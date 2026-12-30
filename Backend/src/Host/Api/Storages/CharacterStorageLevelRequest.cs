using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="LevelVersion">The version of the level the change is based on.</param>
/// <param name="ProtectionLevel">The new level of the Storage, 0 or more.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterStorageLevelRequest(
    [property: JsonRequired] long LevelVersion,
    [property: JsonRequired] int ProtectionLevel)
{
    public StorageLevelChange ToChange() => new(LevelVersion, ProtectionLevel);
}
