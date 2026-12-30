using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

public partial class DatapadEncryptionGameProjection : SingleStreamProjection<DatapadEncryptionGameDocument, Guid>
{
    public DatapadEncryptionGameProjection()
    {
        IncludeType<DatapadEncryptionStarted>();
    }

    public override DatapadEncryptionGameDocument? Evolve(DatapadEncryptionGameDocument? snapshot, Guid id, IEvent e) =>
        e.Data is DatapadEncryptionStarted started
            ? new DatapadEncryptionGameDocument(started.GameStreamId, started.Game, started.OccurredAtUtc)
            : snapshot;
}
