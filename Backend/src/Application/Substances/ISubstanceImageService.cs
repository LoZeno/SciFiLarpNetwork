namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// A substance's optional picture. Stored pictures are kept after they are replaced, so history keeps its references.
/// </summary>
public interface ISubstanceImageService
{
    /// <summary>
    /// Stores a PNG, JPEG, or WebP image of at most 2 MB and 4096 × 4096 pixels as the substance's picture, if the
    /// substance is still at <paramref name="expectedVersion"/>. The format is detected from the content.
    /// </summary>
    Task<SubstanceResult<SubstanceSummary>> SetImageAsync(Guid substanceId, long expectedVersion, byte[] content,
        CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceSummary>> RemoveImageAsync(Guid substanceId, long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<SubstanceImage?> GetImageAsync(Guid imageId, CancellationToken cancellationToken = default);
}
