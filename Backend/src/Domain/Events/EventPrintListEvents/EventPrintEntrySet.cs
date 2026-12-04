using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.EventPrintListEvents;

/// <summary>Adds a subject to an event's print list, or replaces its number of copies when it is already there.</summary>
public sealed record EventPrintEntrySet(
    Guid PrintListId,
    Guid LarpEventId,
    CopySubjectKind Kind,
    Guid SubjectId,
    int Copies,
    DateTimeOffset OccurredAtUtc);
