using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

/// <summary>
/// <see cref="MediaReferenced"/> changes nothing shown; it only moves the stream version, so a removal decided
/// before content started using the media conflicts.
/// </summary>
public partial class MediaProjection : SingleStreamProjection<MediaDocument, Guid>
{
    public MediaProjection()
    {
        IncludeType<MediaUploaded>();
        IncludeType<MediaReferenced>();
        IncludeType<MediaRemoved>();
    }

    public override MediaDocument? Evolve(MediaDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            MediaUploaded uploaded => new MediaDocument(
                uploaded.MediaId,
                uploaded.Origin,
                uploaded.Name,
                uploaded.MediaType,
                uploaded.Kind,
                uploaded.ByteCount,
                uploaded.Width,
                uploaded.Height,
                uploaded.OccurredAtUtc,
                e.UserName,
                IsRemoved: false),
            MediaRemoved when snapshot is not null => snapshot with { IsRemoved = true },
            _ => snapshot
        };
}
