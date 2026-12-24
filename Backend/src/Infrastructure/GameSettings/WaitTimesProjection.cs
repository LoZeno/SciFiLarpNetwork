using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

public partial class WaitTimesProjection : SingleStreamProjection<WaitTimesDocument, Guid>
{
    public WaitTimesProjection()
    {
        IncludeType<WaitTimesSaved>();
    }

    public override WaitTimesDocument? Evolve(WaitTimesDocument? snapshot, Guid id, IEvent e) =>
        e.Data is WaitTimesSaved saved ? new WaitTimesDocument(id, saved.Values) : snapshot;
}
