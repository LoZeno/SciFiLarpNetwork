using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

/// <summary>Starts a copy's stream. The copy identifier, written as 32 hexadecimal digits, is its printed QR code.</summary>
public sealed record CopyPrinted(Guid CopyId, CopySubjectKind Kind, Guid SubjectId, Guid PrintId, DateTimeOffset OccurredAtUtc);
