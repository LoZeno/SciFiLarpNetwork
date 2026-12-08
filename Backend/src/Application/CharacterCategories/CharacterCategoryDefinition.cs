namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <param name="TalentLimit">From 0 to 99, or <see langword="null"/> for no limit.</param>
/// <param name="BaselineTalentId">A talent that is not archived, unless it is the entry's current baseline talent.</param>
public sealed record CharacterCategoryDefinition(string Name, int? TalentLimit, Guid? BaselineTalentId);
