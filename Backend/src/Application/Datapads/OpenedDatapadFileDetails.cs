using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

public sealed record OpenedDatapadFileDetails(
    Guid OpeningId,
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentBlock> BodyBlocks);
