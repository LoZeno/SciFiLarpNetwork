using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// Prints substance cards through the shared print steps. A substance's role never changes, so its card kind never
/// changes either, and every copy of one print reprints on the same card kind; a selection of two card kinds is refused.
/// </summary>
internal sealed class SubstancePrintService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : PrintServiceBase<SubstanceDocument, SubstanceResult<SubstanceCardSet>>(sessions, timeProvider), ISubstancePrintService
{
    protected override CopySubjectKind Kind => CopySubjectKind.Substance;

    protected override int MaxCards => ISubstancePrintService.MaxCards;

    protected override int MaxCopiesPerSubject => ISubstancePrintService.MaxCopiesPerSubstance;

    protected override string SampleQrCode => ISubstancePrintService.SampleQrCode;

    protected override Guid IdOf(SubstanceDocument subject) => subject.Id;

    protected override SubstanceResult<SubstanceCardSet>? Refuse(IReadOnlyCollection<SubstanceDocument> subjects) =>
        IsMixed(subjects) ? SubstanceResult<SubstanceCardSet>.Failure(SubstanceOutcome.MixedCardKinds)
        : subjects.Any(substance => substance.IsArchived) ? SubstanceResult<SubstanceCardSet>.Failure(SubstanceOutcome.SubstanceArchived)
        : null;

    protected override async Task<SubstanceResult<SubstanceCardSet>> CardsAsync(IQuerySession session,
        IReadOnlyDictionary<Guid, SubstanceDocument> subjects, IReadOnlyList<(Guid SubjectId, string QrCode)> cards,
        CancellationToken cancellationToken)
    {
        if (IsMixed(subjects.Values))
        {
            return SubstanceResult<SubstanceCardSet>.Failure(SubstanceOutcome.MixedCardKinds);
        }

        var types = await TypeNamesAsync(session, subjects.Values, cancellationToken);
        return SubstanceResult<SubstanceCardSet>.Success(new SubstanceCardSet(
            SubstanceCardKinds.For(subjects.Values.First().Role),
            [.. cards.Select(card => ToCard(subjects[card.SubjectId], types, card.QrCode))]));
    }

    protected override SubstanceResult<SubstanceCardSet> Failure(CopyOutcome outcome) =>
        SubstanceResult<SubstanceCardSet>.Failure(outcome.ToSubstanceOutcome());

    protected override SubstanceResult<SubstanceCardSet> Unknown(CopyOutcome outcome, IReadOnlyList<Guid> unknownIds) =>
        SubstanceResult<SubstanceCardSet>.Unknown(outcome.ToSubstanceOutcome(), unknownIds);

    private static bool IsMixed(IEnumerable<SubstanceDocument> substances) =>
        substances.Select(substance => SubstanceCardKinds.For(substance.Role)).Distinct().Skip(1).Any();

    private static async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync(IQuerySession session,
        IEnumerable<SubstanceDocument> substances, CancellationToken cancellationToken)
    {
        Guid[] typeIds = [.. substances.Select(substance => substance.SubstanceTypeId).Distinct()];
        return typeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<SubstanceTypeDocument>(cancellationToken, typeIds))
                .ToDictionary(type => type.Id, type => type.Name);
    }

    private static SubstanceCard ToCard(SubstanceDocument substance, IReadOnlyDictionary<Guid, string> types, string qrCode) =>
        new(
            types.GetValueOrDefault(substance.SubstanceTypeId, string.Empty),
            substance.Name,
            qrCode,
            substance.UseMode,
            substance.Description,
            substance.Effect,
            substance.Efficacy,
            substance.ExpiresOn,
            substance.IsArchived);
}
