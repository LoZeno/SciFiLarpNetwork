namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>A recipient of the shown message: the inbox it reached, or the address it did not reach.</summary>
public sealed record MessageRecipientLine(string Text, bool IsDelivered);
