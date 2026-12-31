using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>An open file of a breached Storage, with its text.</summary>
/// <param name="NodeId">The Storage that holds it.</param>
/// <param name="IsDecodingDue">Whether the hacker reads a hacked file for the first time, so its text decodes.</param>
public sealed record BreachFileDetails(
    Guid NodeId,
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    IReadOnlyList<ContentBlock> BodyBlocks,
    bool IsDecodingDue);
