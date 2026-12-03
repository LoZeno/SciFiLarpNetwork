using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>A current file of a datapad with its body.</summary>
/// <param name="Media">The library media the body uses, in the order they first appear.</param>
public sealed record DatapadFileDetails(
    Guid DatapadId,
    DatapadFileSummary File,
    string Body,
    IReadOnlyList<MediaSummary> Media);
