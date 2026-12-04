using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;

public sealed record EventPrintListEntry(CopySubjectKind Kind, Guid SubjectId, int Copies);
