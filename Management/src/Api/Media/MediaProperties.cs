namespace SciFiLarpNetwork.Management.Api.Media;

/// <param name="Origin">The API name of the feature it was uploaded from, such as <c>news</c>.</param>
/// <param name="Kind"><c>picture</c> or <c>video</c>.</param>
internal sealed record MediaProperties(
    Guid MediaId,
    string Name,
    string Origin,
    string MediaType,
    string Kind,
    long ByteCount,
    int? Width,
    int? Height,
    DateTimeOffset UploadedAtUtc,
    string? UploadedBy)
{
    public bool IsVideo => string.Equals(Kind, "video", StringComparison.OrdinalIgnoreCase);
}
