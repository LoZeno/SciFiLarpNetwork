namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <summary>A skill a species gives, with its current name.</summary>
/// <param name="GivesExtraTalent">Whether each count allows one talent beyond the limit.</param>
public sealed record BaselineSkillSummary(Guid SkillId, string Name, int Count, bool IsArchived, bool GivesExtraTalent);
