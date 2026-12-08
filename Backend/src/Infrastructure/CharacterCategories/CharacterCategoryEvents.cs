using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

/// <summary>
/// Creates the events of one list, so the species and character-type lists share every command step. Each list's
/// events carry only its own fields of the definition.
/// </summary>
internal sealed record CharacterCategoryEvents(
    Func<Guid, string, string, CharacterCategoryDefinition, DateTimeOffset, object> Created,
    Func<Guid, string, string, CharacterCategoryDefinition, DateTimeOffset, object> DetailsChanged,
    Func<Guid, DateTimeOffset, object> Archived,
    Func<Guid, DateTimeOffset, object> Unarchived)
{
    private static readonly CharacterCategoryEvents Species = new(
        (id, name, normalizedName, definition, now) =>
            new SpeciesCreated(id, name, normalizedName, [.. definition.BaselineSkills], now),
        (id, name, normalizedName, definition, now) =>
            new SpeciesDetailsChanged(id, name, normalizedName, [.. definition.BaselineSkills], now),
        (id, now) => new SpeciesArchived(id, now),
        (id, now) => new SpeciesUnarchived(id, now));

    private static readonly CharacterCategoryEvents CharacterType = new(
        (id, name, normalizedName, definition, now) =>
            new CharacterTypeCreated(id, name, normalizedName, definition.TalentLimit, definition.BaselineTalentId, now),
        (id, name, normalizedName, definition, now) =>
            new CharacterTypeDetailsChanged(id, name, normalizedName, definition.TalentLimit, definition.BaselineTalentId, now),
        (id, now) => new CharacterTypeArchived(id, now),
        (id, now) => new CharacterTypeUnarchived(id, now));

    public static CharacterCategoryEvents Of(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? Species : CharacterType;
}
