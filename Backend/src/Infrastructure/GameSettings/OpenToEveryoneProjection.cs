using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

public partial class OpenToEveryoneProjection : SingleStreamProjection<OpenToEveryoneDocument, Guid>
{
    public OpenToEveryoneProjection()
    {
        IncludeType<OpenToEveryoneSaved>();
    }

    public override OpenToEveryoneDocument? Evolve(OpenToEveryoneDocument? snapshot, Guid id, IEvent e) =>
        e.Data is OpenToEveryoneSaved saved ? new OpenToEveryoneDocument(id, saved.Values) : snapshot;
}
