using SciFiLarpNetwork.Management.Api.Media;

namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <param name="Media">The library media the body uses.</param>
internal sealed record DatapadFileDetailsProperties(
    Guid DatapadId,
    DatapadFileProperties File,
    string Body,
    IReadOnlyList<MediaProperties> Media);
