using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="IsHacked">Whether only a won challenge opens the file to the player, so a copy of it is less protected.</param>
/// <param name="IsDecodingDue">Whether the player reads a hacked file for the first time, so its text decodes.</param>
/// <param name="IsReadWrite">Whether the player may delete the file (SPEC-66).</param>
/// <param name="Version">The version a delete must be based on.</param>
public sealed record OpenedDatapadFileDetails(
    Guid OpeningId,
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlock> BodyBlocks,
    bool IsHacked,
    bool IsDecodingDue,
    bool IsReadWrite,
    long Version);
