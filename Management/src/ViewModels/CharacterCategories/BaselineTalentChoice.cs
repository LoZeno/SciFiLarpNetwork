namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <param name="TalentId"><see langword="null"/> for no baseline talent.</param>
/// <param name="DisplayName">The name, with a localized archived tag when the talent is archived.</param>
public sealed record BaselineTalentChoice(Guid? TalentId, string Name, bool IsArchived, string DisplayName);
