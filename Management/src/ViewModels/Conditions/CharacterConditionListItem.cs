namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <param name="DisplayName">The name, with a localized tag when the condition was archived after it was assigned.</param>
/// <param name="AssignedAt">When the condition was assigned, in local time.</param>
public sealed record CharacterConditionListItem(
    Guid ConditionId,
    string Name,
    string Description,
    string DisplayName,
    string AssignedAt);
