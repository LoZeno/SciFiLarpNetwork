using Marten;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

/// <summary>Turns a species or character type name typed in the character dialog into a pick.</summary>
internal static class CharacterCategoryPicks
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// The character's current entry is kept, even if archived, when its name is typed. It is also kept when the
        /// client says it showed that entry unchanged and the typed name is a former name of it that no entry has now:
        /// this covers an entry renamed while the dialog was open, whose old name would otherwise create a new entry.
        /// The shown entry alone is not trusted, because a Siren client echoes the hidden field even when the name
        /// changed. Any other existing entry is used with its current baseline talent or skills,
        /// and must not be archived; its stream is marked <c>AlwaysEnforceConsistency</c> so archiving it before this
        /// command commits rejects the commit. A new name creates the entry, giving nothing, in the same commit. A blank name is no entry.
        /// </summary>
        /// <param name="shownEntryId">The entry the client showed and left unchanged, if any.</param>
        public async Task<(RosterOutcome Outcome, CharacterCategoryPick? Pick)> PickCategoryAsync(
            CharacterCategoryList list,
            CharacterCategoryPick? current,
            string? typedName,
            Guid? shownEntryId,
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
                if (current is not null && current.EntryId == shownEntryId &&
                    await HadNameAsync(session, current.EntryId, normalizedName, cancellationToken))
                {
                    return (RosterOutcome.Succeeded, current);
                }

                var entryId = Guid.NewGuid();
                session.Events.StartStream<CharacterCategoryDocument>(entryId,
                    CharacterCategoryEvents.Of(list).Created(
                        entryId, name, normalizedName, CharacterCategoryDefinition.Named(name), now));
                return (RosterOutcome.Succeeded, new CharacterCategoryPick(entryId, null, []));
            }

            var stream = await session.Events.FetchForWriting<CharacterCategoryDocument>(existing.Id, cancellationToken);
            if (stream.Aggregate is not { IsArchived: false } entry)
            {
                return (list == CharacterCategoryList.Species
                    ? RosterOutcome.SpeciesArchived
                    : RosterOutcome.CharacterTypeArchived, null);
            }

            stream.AlwaysEnforceConsistency = true;
            return (RosterOutcome.Succeeded, new CharacterCategoryPick(entry.Id, entry.BaselineTalentId, entry.BaselineSkills));
        }
    }

    private static async Task<bool> HadNameAsync(
        IDocumentSession session,
        Guid entryId,
        string normalizedName,
        CancellationToken cancellationToken) =>
        (await session.Events.FetchStreamAsync(entryId, token: cancellationToken))
        .Any(stored => NormalizedNameOf(stored.Data) == normalizedName);

    private static string? NormalizedNameOf(object data) => data switch
    {
        SpeciesCreated created => created.NormalizedName,
        SpeciesDetailsChanged changed => changed.NormalizedName,
        CharacterTypeCreated created => created.NormalizedName,
        CharacterTypeDetailsChanged changed => changed.NormalizedName,
        _ => null
    };
}
