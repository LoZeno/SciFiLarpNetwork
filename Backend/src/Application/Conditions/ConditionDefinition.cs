namespace SciFiLarpNetwork.Backend.Application.Conditions;

public sealed record ConditionDefinition(string Name, string Description)
{
    /// <summary>Every sample code of the condition, as typed; a code left out is removed.</summary>
    public IReadOnlyList<string> SampleCodes { get; init; } = [];
}
