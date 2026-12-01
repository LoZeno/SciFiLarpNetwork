using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Application.Copies;

/// <summary>A printed copy found by its QR code.</summary>
/// <param name="SubjectId">The item or substance the copy is a copy of, as <paramref name="Kind"/> says.</param>
public sealed record CopyReference(Guid CopyId, CopySubjectKind Kind, Guid SubjectId, bool IsActive);
