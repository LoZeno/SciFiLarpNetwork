using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

public partial class FailureUsesUpInputsProjection : SingleStreamProjection<FailureUsesUpInputsDocument, Guid>
{
    public FailureUsesUpInputsProjection()
    {
        IncludeType<FailureUsesUpInputsSaved>();
    }

    public override FailureUsesUpInputsDocument? Evolve(FailureUsesUpInputsDocument? snapshot, Guid id, IEvent e) =>
        e.Data is FailureUsesUpInputsSaved saved ? new FailureUsesUpInputsDocument(id, saved.Values) : snapshot;
}
