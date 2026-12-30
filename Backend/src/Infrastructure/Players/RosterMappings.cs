using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

internal static class RosterMappings
{
    extension(PlayerDocument player)
    {
        public PlayerSummary ToSummary() =>
            new(
                player.Id,
                player.Number,
                player.DisplayName,
                player.Email,
                player.Phone,
                player.Notes,
                player.Type,
                player.Status,
                player.IsArchived,
                player.Version);
    }

    extension(CharacterStatDocument stat)
    {
        public CharacterStatSummary ToSummary() =>
            new(stat.Id, stat.Name, stat.Type, stat.DefaultNumber, stat.DefaultText, stat.IsArchived, stat.Version);

        /// <summary>The value of a character that has no value of its own for this stat.</summary>
        public CharacterStatValue DefaultValue() =>
            new(stat.Id, stat.Type == CharacterStatType.Number ? stat.DefaultNumber ?? 0 : null, stat.DefaultText);
    }

    extension(CharacterDocument character)
    {
        /// <summary>Whether the character has the default network: always for a PC, and for an NPC unless removed.</summary>
        public bool HasDefaultNetwork => character.Kind == CharacterKind.Pc || !character.DefaultNetworkRemoved;

        /// <param name="stats">Every stat, in the order the summary lists them.</param>
        /// <param name="inboxes">The character's inboxes.</param>
        /// <param name="categories">At least the character's species and character type.</param>
        public CharacterSummary ToSummary(
            string playerDisplayName,
            IReadOnlyList<CharacterStatDocument> stats,
            IEnumerable<InboxDocument> inboxes,
            IReadOnlyDictionary<Guid, CharacterCategoryDocument> categories)
        {
            var values = character.StatValues.ToDictionary(value => value.StatId);
            return new CharacterSummary(
                character.Id,
                character.Number,
                character.PlayerId,
                playerDisplayName,
                character.Name,
                character.Title,
                ToReference(character.Species, categories),
                character.Gender,
                ToReference(character.CharacterType, categories),
                character.ExperiencePoints,
                character.Status,
                character.DeathDate,
                character.Kind,
                character.HasDefaultNetwork,
                character.NetworkIds,
                inboxes.Select(inbox => new InboxSummary(inbox.Id, inbox.NetworkId, inbox.Name, inbox.IsOpen,
                    inbox.ProtectionLevel)).ToArray(),
                character.QrIdentifier,
                stats.Select(stat => ToValueSummary(stat, values.GetValueOrDefault(stat.Id) ?? stat.DefaultValue())).ToArray(),
                character.IsArchived,
                character.Version)
            {
                SignInUserName = character.Credentials?.UserName
            };
        }
    }

    private static CharacterCategoryReference? ToReference(
        CharacterCategoryPick? pick,
        IReadOnlyDictionary<Guid, CharacterCategoryDocument> categories) =>
        pick is not null && categories.TryGetValue(pick.EntryId, out var entry)
            ? new CharacterCategoryReference(entry.Id, entry.Name, entry.IsArchived)
            : null;

    private static CharacterStatValueSummary ToValueSummary(CharacterStatDocument stat, CharacterStatValue value) =>
        stat.Type == CharacterStatType.Number
            ? new CharacterStatValueSummary(stat.Id, stat.Name, stat.Type, value.Number ?? 0, null, stat.IsArchived)
            : new CharacterStatValueSummary(stat.Id, stat.Name, stat.Type, null, value.Text ?? string.Empty, stat.IsArchived);
}
