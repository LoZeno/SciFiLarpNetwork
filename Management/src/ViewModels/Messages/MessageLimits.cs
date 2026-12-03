namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>The limits the API advertises with the message collection.</summary>
/// <param name="MaximumMediaPerMessage">The most pictures and videos one body can place.</param>
public sealed record MessageLimits(int MaximumRecipients, int MaximumTitleLength, int MaximumBodyLength, int MaximumMediaPerMessage);
