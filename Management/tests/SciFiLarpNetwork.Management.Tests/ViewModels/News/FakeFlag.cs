namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>Who flagged a story of the fake API as fake (SPEC-71).</summary>
internal sealed record FakeFlag(Guid CharacterId, DateTimeOffset FlaggedAt);
