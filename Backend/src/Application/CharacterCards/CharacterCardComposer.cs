using System.Globalization;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Application.CharacterCards;

/// <summary>Applies the card content rules to a character's current data.</summary>
public static class CharacterCardComposer
{
    /// <param name="skillCatalog">Every skill, archived or not; it supplies the advanced and card flags.</param>
    /// <param name="cardFlags">Every card flag, in name order.</param>
    public static CharacterCard Compose(
        PlayerSummary player,
        CharacterSummary character,
        CharacterSkillsSummary skills,
        IReadOnlyList<SkillSummary> skillCatalog,
        IReadOnlyList<CardFlagSummary> cardFlags)
    {
        var catalog = skillCatalog.ToDictionary(skill => skill.SkillId);
        return new CharacterCard(
            player.Number,
            player.DisplayName,
            character.Number,
            character.Name,
            character.Title,
            character.Gender,
            character.Species?.Name,
            character.CharacterType?.Name,
            character.QrIdentifier,
            character.ExperiencePoints,
            skills.FreePoints,
            character.IsArchived,
            CardFlagValues(skills, catalog, cardFlags),
            StatValues(character.Stats),
            [.. SpeciesGroup(character, skills, catalog), .. Talents(skills, catalog)]);
    }

    /// <summary>Bought and baseline counts of the skills with each card flag.</summary>
    private static CardFlagValue[] CardFlagValues(
        CharacterSkillsSummary skills,
        Dictionary<Guid, SkillSummary> catalog,
        IReadOnlyList<CardFlagSummary> cardFlags)
    {
        var owned = skills.Skills.Select(purchase => (purchase.SkillId, purchase.Count))
            .Concat(skills.BaselineSkills.Select(baseline => (baseline.SkillId, baseline.Count)))
            .ToArray();
        return cardFlags
            .Select(cardFlag => new CardFlagValue(
                cardFlag.Name,
                owned
                    .Where(skill => catalog.TryGetValue(skill.SkillId, out var summary) &&
                                    summary.CardFlagIds.Contains(cardFlag.CardFlagId))
                    .Sum(skill => skill.Count)))
            .ToArray();
    }

    /// <summary>The baseline skills, listed as if the species were a talent; none without baseline skills.</summary>
    private static IEnumerable<CardTalent> SpeciesGroup(
        CharacterSummary character,
        CharacterSkillsSummary skills,
        Dictionary<Guid, SkillSummary> catalog)
    {
        if (character.Species is not { } species || skills.BaselineSkills.Count == 0)
        {
            yield break;
        }

        yield return new CardTalent(
            species.Name,
            skills.BaselineSkills
                .Select(baseline => new CardSkill(
                    baseline.Name,
                    baseline.Count,
                    catalog.TryGetValue(baseline.SkillId, out var skill) && skill.IsAdvanced))
                .ToArray());
    }

    private static CardStatValue[] StatValues(IReadOnlyList<CharacterStatValueSummary> stats) =>
        stats
            .Where(stat => !stat.IsArchived)
            .Select(stat => new CardStatValue(stat.Name, PrintedValue(stat)))
            .Where(stat => stat.Value.Length > 0)
            .ToArray();

    private static string PrintedValue(CharacterStatValueSummary stat) =>
        stat.Type == CharacterStatType.Number
            ? stat.Number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty
            : stat.Text ?? string.Empty;

    private static CardTalent[] Talents(CharacterSkillsSummary skills, Dictionary<Guid, SkillSummary> catalog) =>
        skills.Talents
            .Select(talent => new CardTalent(
                talent.Name,
                skills.Skills
                    .Where(purchase => purchase.TalentId == talent.TalentId)
                    .Select(purchase => new CardSkill(
                        purchase.Name,
                        purchase.Count,
                        catalog.TryGetValue(purchase.SkillId, out var skill) && skill.IsAdvanced))
                    .ToArray()))
            .ToArray();
}
