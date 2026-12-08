using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

/// <summary>Creates the events of one list, so the species and character-type lists share every command step.</summary>
internal sealed record CharacterCategoryEvents(
    Func<Guid, string, string, int?, Guid?, DateTimeOffset, object> Created,
    Func<Guid, string, string, int?, Guid?, DateTimeOffset, object> DetailsChanged,
    Func<Guid, DateTimeOffset, object> Archived,
    Func<Guid, DateTimeOffset, object> Unarchived)
{
    private static readonly CharacterCategoryEvents Species = new(
        (id, name, normalizedName, limit, baseline, now) => new SpeciesCreated(id, name, normalizedName, limit, baseline, now),
        (id, name, normalizedName, limit, baseline, now) =>
            new SpeciesDetailsChanged(id, name, normalizedName, limit, baseline, now),
        (id, now) => new SpeciesArchived(id, now),
        (id, now) => new SpeciesUnarchived(id, now));

    private static readonly CharacterCategoryEvents CharacterType = new(
        (id, name, normalizedName, limit, baseline, now) =>
            new CharacterTypeCreated(id, name, normalizedName, limit, baseline, now),
        (id, name, normalizedName, limit, baseline, now) =>
            new CharacterTypeDetailsChanged(id, name, normalizedName, limit, baseline, now),
        (id, now) => new CharacterTypeArchived(id, now),
        (id, now) => new CharacterTypeUnarchived(id, now));

    public static CharacterCategoryEvents Of(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? Species : CharacterType;
}
