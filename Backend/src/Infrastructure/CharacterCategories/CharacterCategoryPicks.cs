using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

/// <summary>Turns a species or character type name typed in the character dialog into a pick.</summary>
internal static class CharacterCategoryPicks
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// The character's current entry is kept, even if archived, when the same name is typed. Any other existing
        /// entry is used with its current baseline talent, and must not be archived; its stream is marked
        /// <c>AlwaysEnforceConsistency</c> so archiving it before this command commits rejects the commit. A new name
        /// creates the entry, with no talent limit and no baseline talent, in the same commit. A blank name is no entry.
        /// </summary>
        public async Task<(RosterOutcome Outcome, CharacterCategoryPick? Pick)> PickCategoryAsync(
            CharacterCategoryList list,
            CharacterCategoryPick? current,
            string? typedName,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            if (CharacterTexts.Normalize(typedName) is not { } name)
            {
                return (RosterOutcome.Succeeded, null);
            }

            var normalizedName = CatalogNames.Normalize(name);
            if (current is not null &&
                (await session.LoadAsync<CharacterCategoryDocument>(current.EntryId, cancellationToken))?.NormalizedName ==
                normalizedName)
            {
                return (RosterOutcome.Succeeded, current);
            }

            if (await session.FindCategoryEntryAsync(list, normalizedName, cancellationToken) is not { } existing)
            {
                var entryId = Guid.NewGuid();
                session.Events.StartStream<CharacterCategoryDocument>(entryId,
                    CharacterCategoryEvents.Of(list).Created(entryId, name, normalizedName, null, null, now));
                return (RosterOutcome.Succeeded, new CharacterCategoryPick(entryId, null));
            }

            var stream = await session.Events.FetchForWriting<CharacterCategoryDocument>(existing.Id, cancellationToken);
            if (stream.Aggregate is not { IsArchived: false } entry)
            {
                return (list == CharacterCategoryList.Species
                    ? RosterOutcome.SpeciesArchived
                    : RosterOutcome.CharacterTypeArchived, null);
            }

            stream.AlwaysEnforceConsistency = true;
            return (RosterOutcome.Succeeded, new CharacterCategoryPick(entry.Id, entry.BaselineTalentId));
        }
    }
}
