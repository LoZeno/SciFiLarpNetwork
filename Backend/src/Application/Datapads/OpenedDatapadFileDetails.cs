using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="LessProtectedCopy">
/// What <b>Save to Storage</b> warns about; <see langword="null"/> without a warning. It has levels only while the game
/// settings show levels to hackers (SPEC-26).
/// </param>
/// <param name="IsDecodingDue">Whether the player reads a hacked file for the first time, so its text decodes.</param>
/// <param name="IsReadWrite">Whether the player may delete the file (SPEC-66).</param>
/// <param name="Version">The version a delete must be based on.</param>
public sealed record OpenedDatapadFileDetails(
    Guid OpeningId,
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlock> BodyBlocks,
    LessProtectedCopy? LessProtectedCopy,
    bool IsDecodingDue,
    bool IsReadWrite,
    long Version);
