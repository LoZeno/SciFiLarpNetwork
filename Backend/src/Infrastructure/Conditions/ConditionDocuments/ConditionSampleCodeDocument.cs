namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;

/// <summary>
/// The condition a sample code points to. The code itself is the identifier, so two conditions can never have the same
/// one, even when they are saved at the same moment.
/// </summary>
/// <param name="Id">The code in its stored form.</param>
public sealed record ConditionSampleCodeDocument(string Id, Guid ConditionId);
