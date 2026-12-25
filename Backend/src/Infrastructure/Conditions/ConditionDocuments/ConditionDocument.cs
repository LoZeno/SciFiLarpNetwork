namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;

public sealed record ConditionDocument(
    Guid Id,
    string Name,
    string NormalizedName,
    string Description,
    bool IsArchived)
{
    /// <summary>In alphabetical order. A condition saved before sample codes existed has none.</summary>
    public IReadOnlyList<string> SampleCodes { get; init; } = [];

    /// <summary>The condition stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
