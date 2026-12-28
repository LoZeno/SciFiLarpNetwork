namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

internal sealed class FakeHackingPlug(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string Kind { get; set; } = "guarantee";

    public int? Level { get; set; } = 3;

    public decimal? BoostLevels { get; set; }

    public int? CeilingDifficulty { get; set; }

    public string UsageMode { get; set; } = "limited";

    public int? RemainingUses { get; set; } = 2;

    public bool IsArchived { get; set; }

    public bool HasCode { get; set; } = true;

    public long Version { get; set; } = 1;

    /// <summary>Who used the plug and on which target, the newest use first.</summary>
    public List<(string Character, string Target)> Uses { get; } = [];
}
