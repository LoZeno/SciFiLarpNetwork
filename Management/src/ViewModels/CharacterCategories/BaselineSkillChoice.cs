namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>A skill a species may give.</summary>
/// <param name="IsMultiPurchase">Whether the species may give it more than once.</param>
/// <param name="DisplayName">The name, with a localized archived tag when the skill is archived.</param>
public sealed record BaselineSkillChoice(Guid SkillId, string Name, bool IsMultiPurchase, bool IsArchived, string DisplayName);
