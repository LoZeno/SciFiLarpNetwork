namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>A skill the character can buy through one of its talents.</summary>
/// <param name="MissesRequirements">Whether the character, as shown in the window, does not meet what the skill needs.</param>
public sealed record SkillOffer(Guid SkillId, Guid TalentId, string Title, bool MissesRequirements);
