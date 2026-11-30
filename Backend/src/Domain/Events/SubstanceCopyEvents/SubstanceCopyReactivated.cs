namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;

public sealed record SubstanceCopyReactivated(Guid CopyId, Guid SubstanceId, DateTimeOffset OccurredAtUtc);
