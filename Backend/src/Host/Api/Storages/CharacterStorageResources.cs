using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>
/// Builds the Siren representations of a character's Storages for administrators (SPEC-39). Folders and files are
/// read-only; only the level of the Storage itself can be set (SPEC-69).
/// </summary>
internal sealed class CharacterStorageResources(IApplicationText text, string pathBase, bool canWrite)
{
    private readonly MediaResources _media = new(text, pathBase, canWrite: false);

    private string CharacterPath(Guid characterId) => $"{pathBase}/api/v1/characters/{characterId:D}";

    private string StoragesPath(Guid characterId) => $"{CharacterPath(characterId)}/storages";

    private string StoragePath(Guid characterId, Guid networkId) => $"{StoragesPath(characterId)}/{networkId:D}";

    private string FilePath(Guid characterId, Guid networkId, Guid fileId) =>
        $"{StoragePath(characterId, networkId)}/files/{fileId:D}";

    public SirenEntity<CharacterStorageCollectionProperties> Collection(Guid characterId,
        IReadOnlyList<CharacterStorageSummary> storages) =>
        new()
        {
            Class = ["character-storage-collection"],
            Properties = new CharacterStorageCollectionProperties(characterId, storages.Count),
            Entities =
            [
                .. storages.Select(storage => new SirenSubEntity
                {
                    Rel = [SirenRelations.CharacterStorage],
                    Class = ["character-storage"],
                    Href = StoragePath(characterId, storage.NetworkId),
                    Properties = SirenJson.ToElement(storage)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = StoragesPath(characterId) },
                new SirenLink { Rel = ["up"], Href = CharacterPath(characterId) }
            ]
        };

    public SirenEntity<CharacterStorageDetails> Storage(CharacterStorageDetails storage) =>
        new()
        {
            Class = ["character-storage"],
            Properties = storage,
            Entities =
            [
                .. storage.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.CharacterStorageFile],
                    Class = ["character-storage-file"],
                    Href = FilePath(storage.CharacterId, storage.Storage.NetworkId, file.FileId),
                    Properties = SirenJson.ToElement(file)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = StoragePath(storage.CharacterId, storage.Storage.NetworkId) },
                new SirenLink { Rel = ["collection"], Href = StoragesPath(storage.CharacterId) },
                new SirenLink { Rel = [SirenRelations.Media], Href = _media.MediaPath }
            ],
            Actions = canWrite ? [SetLevelAction(storage)] : []
        };

    private SirenAction SetLevelAction(CharacterStorageDetails storage) =>
        new()
        {
            Name = "set-storage-level",
            Href = $"{StoragePath(storage.CharacterId, storage.Storage.NetworkId)}/level",
            Method = "PUT",
            Type = "application/json",
            Title = text.GetLocalizedText("personalFiles.setLevel"),
            Fields =
            [
                new SirenField { Name = "levelVersion", Type = "hidden", Value = SirenJson.ToElement(storage.LevelVersion) },
                new SirenField
                {
                    Name = "protectionLevel",
                    Type = "number",
                    Title = text.GetLocalizedText("networks.protectionLevel"),
                    Value = SirenJson.ToElement(storage.ProtectionLevel)
                }
            ]
        };

    public SirenEntity<CharacterStorageFileDetails> File(CharacterStorageFileDetails file) =>
        new()
        {
            Class = ["character-storage-file"],
            Properties = file,
            Entities = [.. file.Media.Select(_media.MediaEntity)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = FilePath(file.CharacterId, file.NetworkId, file.File.FileId) },
                new SirenLink { Rel = ["up"], Href = StoragePath(file.CharacterId, file.NetworkId) },
                new SirenLink { Rel = [SirenRelations.Media], Href = _media.MediaPath }
            ]
        };
}
