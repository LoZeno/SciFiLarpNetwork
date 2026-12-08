namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

internal sealed record FakeInbox(Guid CharacterId, Guid NetworkId, string Name, bool IsOpen = true);
