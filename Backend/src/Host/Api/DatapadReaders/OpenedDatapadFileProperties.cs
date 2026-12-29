using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="LessProtectedCopy">
/// What <b>Save to Storage</b> warns about; <see langword="null"/> without a warning. It has levels only while the game
/// settings show levels to hackers (SPEC-26).
/// </param>
/// <param name="Version">The version a delete must be based on.</param>
public sealed record OpenedDatapadFileProperties(
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    LessProtectedCopy? LessProtectedCopy,
    long Version);
