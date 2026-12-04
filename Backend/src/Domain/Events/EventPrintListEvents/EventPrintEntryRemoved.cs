using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.EventPrintListEvents;

public sealed record EventPrintEntryRemoved(
    Guid PrintListId,
    Guid LarpEventId,
    CopySubjectKind Kind,
    Guid SubjectId,
    DateTimeOffset OccurredAtUtc);
