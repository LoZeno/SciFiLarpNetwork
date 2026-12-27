using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

public partial class HackingSettingsProjection : SingleStreamProjection<HackingSettingsDocument, Guid>
{
    public HackingSettingsProjection()
    {
        IncludeType<HackingSettingsSaved>();
    }

    public override HackingSettingsDocument? Evolve(HackingSettingsDocument? snapshot, Guid id, IEvent e) =>
        e.Data is HackingSettingsSaved saved ? new HackingSettingsDocument(id, saved.Values) : snapshot;
}
