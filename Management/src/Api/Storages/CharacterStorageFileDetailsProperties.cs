using SciFiLarpNetwork.Management.Api.Media;

namespace SciFiLarpNetwork.Management.Api.Storages;

/// <param name="Body">The Markdown body as the character wrote or copied it.</param>
/// <param name="Media">The library media the body uses.</param>
internal sealed record CharacterStorageFileDetailsProperties(
    Guid CharacterId,
    Guid NetworkId,
    CharacterStorageFileProperties File,
    string Body,
    IReadOnlyList<MediaProperties> Media);
