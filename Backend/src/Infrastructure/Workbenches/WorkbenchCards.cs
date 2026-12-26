using Marten;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// The input cards of a mix, always resolved from the copies the server printed, so a client cannot make up an input.
/// </summary>
internal static class WorkbenchCards
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// Reads the cards of a mix. Archived inputs and cards past their expiry date still work.
        /// </summary>
        /// <returns>The mixed inputs, one for each card; or why the mix is refused, with the used-up cards.</returns>
        public async Task<(IReadOnlyList<Guid> SubjectIds, WorkbenchAttemptAnswer? Refusal)> ReadMixAsync(
            WorkbenchDefinition workbench,
            IReadOnlyList<Guid> cardIds,
            CancellationToken cancellationToken)
        {
            if (cardIds.Count == 0 || cardIds.Count > WorkbenchRules.MaximumCards)
            {
                return Refused(WorkbenchAnswerOutcome.InvalidCardCount);
            }

            if (cardIds.Distinct().Count() != cardIds.Count)
            {
                return Refused(WorkbenchAnswerOutcome.CardAlreadyOnBench);
            }

            var copies = (await session.LoadManyAsync<CopyDocument>(cancellationToken, [.. cardIds]))
                .ToDictionary(copy => copy.Id);
            if (copies.Count != cardIds.Count)
            {
                return Refused(WorkbenchAnswerOutcome.CodeNotRecognized);
            }

            Guid[] subjectIds = [.. cardIds.Select(id => copies[id].SubjectId)];
            if (copies.Values.Any(copy => copy.Kind != workbench.SubjectKind)
                || !await session.AreInputsAsync(workbench, [.. subjectIds.Distinct()], cancellationToken))
            {
                return Refused(WorkbenchAnswerOutcome.WrongCardKind);
            }

            Guid[] usedUp = [.. cardIds.Where(id => !copies[id].IsActive)];
            return usedUp.Length > 0 ? ([], WorkbenchAttemptAnswer.UsedUp(usedUp)) : (subjectIds, null);
        }

        private async Task<bool> AreInputsAsync(WorkbenchDefinition workbench, Guid[] subjectIds,
            CancellationToken cancellationToken) =>
            (await WorkbenchCatalogs.Of(workbench.SubjectKind).LoadInputNamesAsync(session, subjectIds, cancellationToken))
            .Count == subjectIds.Length;
    }

    private static (IReadOnlyList<Guid>, WorkbenchAttemptAnswer?) Refused(WorkbenchAnswerOutcome outcome) =>
        ([], WorkbenchAttemptAnswer.Refused(outcome));
}
