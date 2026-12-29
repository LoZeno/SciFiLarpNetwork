using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="IsHacked">Whether others need a hack to read the file, so a copy of it is less protected.</param>
/// <param name="Version">The version a delete must be based on.</param>
public sealed record OpenedDatapadFileProperties(
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    bool IsHacked,
    long Version);
