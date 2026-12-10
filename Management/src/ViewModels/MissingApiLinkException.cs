namespace SciFiLarpNetwork.Management.ViewModels;

/// <summary>The server's response left out a link or action that a screen needs.</summary>
internal sealed class MissingApiLinkException() : InvalidOperationException("The API did not advertise the link or action this screen needs.");
