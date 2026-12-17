namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <param name="MissesRequirements">Whether the character, as shown in the window, does not meet what the talent needs.</param>
public sealed record TalentChoice(Guid TalentId, string Title, bool MissesRequirements = false);
