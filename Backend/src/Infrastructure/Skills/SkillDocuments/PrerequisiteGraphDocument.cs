namespace SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

/// <summary>A prerequisite-graph stream's state: which entry's prerequisites changed last.</summary>
public sealed record PrerequisiteGraphDocument(Guid Id, Guid LastChangedEntryId)
{
    /// <summary>The well-known id of the skills' prerequisite-graph stream.</summary>
    public static readonly Guid SkillStreamId = new("b3d7e5a1-92c4-4f0e-8a6b-1d2c3e4f5a60");

    /// <summary>The well-known id of the talents' prerequisite-graph stream.</summary>
    public static readonly Guid TalentStreamId = new("5e0c2a7f-3b1d-4c86-9f2e-7a8b6d4c1e93");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
