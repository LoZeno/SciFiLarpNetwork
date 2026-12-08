namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <param name="Species">The species the talent may require: those not archived, and archived ones it already requires.</param>
/// <param name="CharacterTypes">The character types the talent may require, chosen like <paramref name="Species"/>.</param>
/// <param name="Talents">Every other talent, archived ones included.</param>
public sealed record TalentEditorChoices(
    IReadOnlyList<PrerequisiteCandidate> Species,
    IReadOnlyList<PrerequisiteCandidate> CharacterTypes,
    IReadOnlyList<PrerequisiteCandidate> Talents);
