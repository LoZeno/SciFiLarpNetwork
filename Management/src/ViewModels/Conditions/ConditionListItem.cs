namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <param name="DisplayName">The name, with a localized tag for archived conditions.</param>
public sealed record ConditionListItem(
    Guid ConditionId,
    string Name,
    string Description,
    bool IsArchived,
    string Href,
    string DisplayName)
{
    public IReadOnlyList<string> SampleCodes { get; init; } = [];
}
