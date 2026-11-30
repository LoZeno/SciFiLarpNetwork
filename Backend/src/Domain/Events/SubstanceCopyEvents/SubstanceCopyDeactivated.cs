namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;

public sealed record SubstanceCopyDeactivated(Guid CopyId, Guid SubstanceId, DateTimeOffset OccurredAtUtc);
