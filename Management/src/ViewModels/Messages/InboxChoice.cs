namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>An inbox that can send or get a message.</summary>
/// <param name="Address">The inbox address, such as <c>#vex-tarn@core</c>; missing when the inbox cannot be found.</param>
/// <param name="DisplayName">The character's running number and name, with the address.</param>
/// <param name="Label">The address alone, with the closed tag when the inbox is closed.</param>
public sealed record InboxChoice(Guid InboxId, Guid CharacterId, string? Address, string DisplayName, string Label, bool IsOpen);
