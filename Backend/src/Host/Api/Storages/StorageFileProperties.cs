using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="Body">The Markdown body, for the editor.</param>
/// <param name="BodyBlocks">The body as the blocks a client draws.</param>
public sealed record StorageFileProperties(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    long Version,
    string Body,
    IReadOnlyList<ContentBlockProperties> BodyBlocks);
