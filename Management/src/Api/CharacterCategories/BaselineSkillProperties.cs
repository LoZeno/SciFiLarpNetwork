namespace SciFiLarpNetwork.Management.Api.CharacterCategories;

/// <summary>A skill a species gives, with its count.</summary>
internal sealed record BaselineSkillProperties(Guid SkillId, string Name, int Count, bool IsArchived, bool GivesExtraTalent);
