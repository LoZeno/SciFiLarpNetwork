using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="Notes">The notes as typed; empty when there are none.</param>
/// <param name="NotesBlocks">The notes as they are shown.</param>
/// <param name="LinkVersion">As in <see cref="ContactSummaryProperties.LinkVersion"/>.</param>
public sealed record ContactProperties(
    Guid ContactId,
    string Name,
    string Address,
    string Notes,
    IReadOnlyList<ContentBlockProperties> NotesBlocks,
    long Version,
    long? LinkVersion);
