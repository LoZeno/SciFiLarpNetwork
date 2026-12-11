using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

public partial class DeviceProjection : SingleStreamProjection<DeviceDocument, Guid>
{
    public DeviceProjection()
    {
        IncludeType<DeviceRegistered>();
        IncludeType<DeviceNetworksChanged>();
        IncludeType<DeviceUnregistered>();
    }

    public override DeviceDocument? Evolve(DeviceDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            DeviceRegistered registered => new DeviceDocument(
                registered.DeviceId,
                registered.Name,
                registered.NormalizedName,
                registered.NetworkIds,
                registered.OccurredAtUtc,
                e.UserName),
            DeviceNetworksChanged changed when snapshot is not null => snapshot with { NetworkIds = changed.NetworkIds },
            DeviceUnregistered => null,
            _ => snapshot
        };
}
