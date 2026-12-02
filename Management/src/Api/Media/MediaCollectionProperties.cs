namespace SciFiLarpNetwork.Management.Api.Media;

/// <param name="Origin">The API name of the origin the list is filtered by; <see langword="null"/> for every origin.</param>
/// <param name="Origins">The API names of every origin.</param>
internal sealed record MediaCollectionProperties(
    string Title,
    string Description,
    string? Origin,
    IReadOnlyList<string> Origins,
    long MaximumPictureByteCount,
    long MaximumVideoByteCount,
    int MaximumPixelDimension,
    int MaximumNameLength,
    IReadOnlyList<string> PictureMediaTypes,
    IReadOnlyList<string> VideoMediaTypes);
