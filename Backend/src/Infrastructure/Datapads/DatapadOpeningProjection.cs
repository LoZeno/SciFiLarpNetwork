using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

public partial class DatapadOpeningProjection : SingleStreamProjection<DatapadOpeningDocument, Guid>
{
    public DatapadOpeningProjection() => IncludeType<DatapadOpened>();

    public override DatapadOpeningDocument? Evolve(DatapadOpeningDocument? snapshot, Guid id, IEvent e) =>
        e.Data is DatapadOpened opened
            ? new DatapadOpeningDocument(opened.OpeningId, opened.CharacterSessionId, opened.CharacterId,
                opened.DatapadId, opened.AccessCode, opened.CopyId, opened.OccurredAtUtc)
            : snapshot;
}
