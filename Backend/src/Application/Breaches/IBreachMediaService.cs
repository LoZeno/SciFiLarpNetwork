using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>The pictures and videos a hacker may load in a breach (SPEC-68).</summary>
public interface IBreachMediaService
{
    /// <returns><see langword="null"/> unless something open in the breach places the media.</returns>
    Task<MediaContent?> OpenAsync(OpenBreach breach, Guid mediaId, CancellationToken cancellationToken = default);
}
