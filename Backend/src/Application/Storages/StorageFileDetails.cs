using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="Body">The Markdown body as written or copied.</param>
/// <param name="BodyBlocks">The body as the blocks a client draws.</param>
public sealed record StorageFileDetails(StorageFileSummary File, string Body, IReadOnlyList<ContentBlock> BodyBlocks);
