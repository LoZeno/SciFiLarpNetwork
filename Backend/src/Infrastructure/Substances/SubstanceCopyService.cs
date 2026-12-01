using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

internal sealed class SubstanceCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : CopyServiceBase<SubstanceDocument, SubstanceCopySummary, SubstanceResult<SubstanceCopySummary>>(sessions, timeProvider),
        ISubstanceCopyService
{
    protected override CopySubjectKind Kind => CopySubjectKind.Substance;

    protected override SubstanceCopySummary ToSummary(CopyDocument copy, AdministratorNames administrators) =>
        new(
            copy.Id,
            CopyCodes.Format(copy.Id),
            copy.SubjectId,
            copy.PrintId,
            copy.PrintedAtUtc,
            administrators.Describe(copy.PrintedBy),
            copy.IsActive,
            copy.ChangedAtUtc,
            administrators.Describe(copy.ChangedBy));

    protected override SubstanceResult<SubstanceCopySummary> Success(SubstanceCopySummary summary) =>
        SubstanceResult<SubstanceCopySummary>.Success(summary);

    protected override SubstanceResult<SubstanceCopySummary> Failure(CopyOutcome outcome) =>
        SubstanceResult<SubstanceCopySummary>.Failure(outcome.ToSubstanceOutcome());
}
