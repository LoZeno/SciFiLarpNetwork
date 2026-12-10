using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

public partial class RegistrationCodeProjection : SingleStreamProjection<RegistrationCodeDocument, Guid>
{
    public RegistrationCodeProjection()
    {
        IncludeType<RegistrationCodeIssued>();
        IncludeType<RegistrationCodeUsed>();
        IncludeType<RegistrationCodeCancelled>();
    }

    public override RegistrationCodeDocument? Evolve(RegistrationCodeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            RegistrationCodeIssued issued => new RegistrationCodeDocument(
                issued.CodeId,
                issued.NetworkIds,
                e.UserName,
                issued.OccurredAtUtc,
                issued.ExpiresAtUtc,
                RegistrationCodeState.Unused),
            RegistrationCodeUsed when snapshot is not null => snapshot with { State = RegistrationCodeState.Used },
            RegistrationCodeCancelled when snapshot is not null => snapshot with { State = RegistrationCodeState.Cancelled },
            _ => snapshot
        };
}
