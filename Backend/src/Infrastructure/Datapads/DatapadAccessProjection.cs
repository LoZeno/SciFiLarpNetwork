using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

public partial class DatapadAccessProjection : SingleStreamProjection<DatapadAccessDocument, Guid>
{
    public DatapadAccessProjection()
    {
        IncludeType<DatapadItemHacked>();
        IncludeType<HackedDatapadFileDecoded>();
    }

    public override DatapadAccessDocument? Evolve(DatapadAccessDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            DatapadItemHacked hacked => WithHack(
                snapshot ?? new DatapadAccessDocument(id, hacked.CharacterId, hacked.DatapadId, [], []), hacked),
            HackedDatapadFileDecoded decoded when snapshot is not null => snapshot with
            {
                DecodedFileIds = [.. snapshot.DecodedFileIds, decoded.FileId]
            },
            _ => snapshot
        };

    private static DatapadAccessDocument WithHack(DatapadAccessDocument access, DatapadItemHacked hacked) =>
        access with
        {
            Hacks =
            [
                .. access.Hacks.Where(hack => hack.OpenUntilUtc > hacked.OccurredAtUtc),
                new StoredDatapadHack(hacked.ItemId, hacked.DatapadVersion, hacked.OpenUntilUtc)
            ]
        };
}
