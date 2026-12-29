using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="IsHacked">Whether only a won challenge opens the file to the player, so a copy of it is less protected.</param>
/// <param name="Version">The version a delete must be based on.</param>
public sealed record OpenedDatapadFileProperties(
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    bool IsHacked,
    long Version);
