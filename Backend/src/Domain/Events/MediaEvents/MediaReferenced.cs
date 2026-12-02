using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;

/// <summary>
/// Content started using the media. It is appended to the media's stream, so a removal decided on an older version
/// of the media conflicts with it instead of removing media that content now shows.
/// </summary>
/// <param name="UsedBy">The feature of the content.</param>
/// <param name="ContentId">The news story, or other content, that uses the media.</param>
public sealed record MediaReferenced(Guid MediaId, MediaOrigin UsedBy, Guid ContentId, DateTimeOffset OccurredAtUtc);
