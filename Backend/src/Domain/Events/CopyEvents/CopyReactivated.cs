using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

public sealed record CopyReactivated(Guid CopyId, CopySubjectKind Kind, Guid SubjectId, DateTimeOffset OccurredAtUtc);
