namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <summary>A skill, talent, species, or character type that can be chosen as a prerequisite.</summary>
/// <param name="DisplayName">The name, with a localized archived tag when the entry is archived.</param>
public sealed record PrerequisiteCandidate(Guid Id, string Name, bool IsArchived, string DisplayName);
