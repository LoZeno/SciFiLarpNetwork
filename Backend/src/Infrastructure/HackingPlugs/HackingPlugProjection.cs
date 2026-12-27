using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

public partial class HackingPlugProjection : SingleStreamProjection<HackingPlugDocument, Guid>
{
    public HackingPlugProjection()
    {
        IncludeType<HackingPlugCreated>();
        IncludeType<HackingPlugDetailsChanged>();
        IncludeType<HackingPlugCodeRegenerated>();
        IncludeType<HackingPlugUsed>();
        IncludeType<HackingPlugArchived>();
        IncludeType<HackingPlugUnarchived>();
    }

    public override HackingPlugDocument? Evolve(HackingPlugDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            HackingPlugCreated created => new HackingPlugDocument(
                created.PlugId,
                created.Name,
                created.NormalizedName,
                created.Power,
                created.UsageMode,
                created.RemainingUses,
                IsArchived: false),
            HackingPlugDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                Power = changed.Power,
                UsageMode = changed.UsageMode,
                RemainingUses = changed.RemainingUses
            },
            HackingPlugUsed when snapshot is not null => snapshot with { RemainingUses = snapshot.RemainingUses - 1 },
            HackingPlugArchived when snapshot is not null => snapshot with { IsArchived = true },
            HackingPlugUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
