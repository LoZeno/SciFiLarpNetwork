using Marten;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// Decides how an attempt ends, and adds its effects to the session: the used-up cards and the product. Every card is
/// changed at the version read here, so of two attempts on the same card only one can commit.
/// </summary>
internal static class WorkbenchCompletion
{
    extension(IDocumentSession session)
    {
        /// <returns>The event that completes the attempt; the caller appends it to the character's stream.</returns>
        public async Task<WorkbenchAttemptCompleted> CompleteAsync(
            WorkbenchAttemptDocument attempt,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            // One order for every attempt, so two that share cards never wait for each other in a circle.
            Guid[] cardIds = [.. attempt.CardIds.Order()];
            var cards = await session.Events.FetchManyForWriting<CopyDocument>(cardIds, cancellationToken);
            Guid[] usedUpElsewhere =
                [.. cards.Select(card => card.Aggregate).OfType<CopyDocument>().Where(card => !card.IsActive).Select(card => card.Id)];
            if (usedUpElsewhere.Length > 0)
            {
                return Completed(attempt, WorkbenchOutcome.CardUsedUpElsewhere, now, usedUpElsewhere);
            }

            var outcome = await session.DecideAsync(attempt, cancellationToken);
            if (outcome is not (WorkbenchOutcome.Made or WorkbenchOutcome.NothingMadeUsedUp))
            {
                return Completed(attempt, outcome, now);
            }

            foreach (var card in cards)
            {
                var copy = card.Aggregate!;
                card.AppendOne(new CopyDeactivated(copy.Id, copy.Kind, copy.SubjectId, now));
            }

            return outcome == WorkbenchOutcome.Made
                ? Completed(attempt, outcome, now, productId: session.StartProduct(attempt, now))
                : Completed(attempt, outcome, now);
        }

        private async Task<WorkbenchOutcome> DecideAsync(WorkbenchAttemptDocument attempt, CancellationToken cancellationToken)
        {
            switch (attempt.Match)
            {
                case WorkbenchMatch.BeyondSkill:
                    return WorkbenchOutcome.BeyondSkill;
                case WorkbenchMatch.Nothing:
                    return attempt.FailureUsesUpInputs ? WorkbenchOutcome.NothingMadeUsedUp : WorkbenchOutcome.NothingMade;
            }

            var product = await session.Events.FetchForWriting<SubstanceDocument>(attempt.ProductSubjectId!.Value, cancellationToken);
            product.AlwaysEnforceConsistency = true;

            // The mix was right, so a product archived during the wait never costs the player the cards.
            return product.Aggregate is { IsArchived: false } ? WorkbenchOutcome.Made : WorkbenchOutcome.NothingMade;
        }

        private Guid StartProduct(WorkbenchAttemptDocument attempt, DateTimeOffset now)
        {
            var productId = Guid.NewGuid();
            session.Events.StartStream<WorkbenchProductDocument>(productId, new WorkbenchProductMade(
                productId, attempt.Id, attempt.CharacterId, attempt.Workbench, attempt.ProductKind!.Value,
                attempt.ProductSubjectId!.Value, PickupCodes.Create(), now));
            return productId;
        }
    }

    private static WorkbenchAttemptCompleted Completed(WorkbenchAttemptDocument attempt, WorkbenchOutcome outcome,
        DateTimeOffset now, Guid[]? usedUpElsewhere = null, Guid? productId = null) =>
        new(attempt.Id, attempt.CharacterId, outcome, usedUpElsewhere ?? [], productId, now);
}
