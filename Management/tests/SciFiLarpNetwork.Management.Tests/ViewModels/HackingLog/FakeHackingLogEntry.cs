namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;

internal sealed record FakeHackingLogEntry(string TargetName)
{
    /// <summary>Given when the entry is added to the log.</summary>
    public Guid Id { get; set; }

    public Guid? EventId { get; init; } = FakeHackingLogApi.CurrentEventId;

    public DateOnly Day { get; init; } = new(2026, 12, 4);

    public string Kind { get; init; } = "challengeStarted";

    public string Target { get; init; } = "datapad";

    public Guid? CharacterId { get; init; } = FakeHackingLogApi.KiraId;

    public string? AdministratorName { get; init; }

    public Guid? NetworkId { get; init; }

    public Guid? DeviceId { get; init; }

    public string? DeviceName { get; init; }

    public Guid? DatapadId { get; init; }

    public Guid? BreachId { get; init; }

    public string? Failure { get; init; }

    public int? Difficulty { get; init; } = 5;

    public int? CharacterLevel { get; init; } = 3;

    public string? PlugName { get; init; }

    public int? OldLevel { get; init; }

    public int? NewLevel { get; init; }
}
