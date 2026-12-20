using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="Notes">The notes as typed, for editing.</param>
/// <param name="NotesBlocks">The notes as players see them.</param>
public sealed record ContactDetails(
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    IReadOnlyList<ContentBlock> NotesBlocks,
    long Version);
