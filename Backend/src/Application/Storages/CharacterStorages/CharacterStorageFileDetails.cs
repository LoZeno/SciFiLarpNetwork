using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>A current file of a character's Storage with its body.</summary>
/// <param name="Body">The Markdown body as written or copied.</param>
/// <param name="Media">The library media the body uses, in the order they first appear.</param>
public sealed record CharacterStorageFileDetails(
    Guid CharacterId,
    Guid NetworkId,
    CharacterStorageFile File,
    string Body,
    IReadOnlyList<MediaSummary> Media);
