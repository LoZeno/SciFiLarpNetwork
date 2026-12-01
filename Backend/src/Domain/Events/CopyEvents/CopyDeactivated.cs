using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

public sealed record CopyDeactivated(Guid CopyId, CopySubjectKind Kind, Guid SubjectId, DateTimeOffset OccurredAtUtc);
