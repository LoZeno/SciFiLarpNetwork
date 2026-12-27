namespace SciFiLarpNetwork.Management.Api.HackingPlugs;

/// <summary>What a screen does with the live hacking plug updates.</summary>
/// <param name="OnPlugsChanged">Runs after a plug was made, edited, archived or used, or its card was printed.</param>
/// <param name="OnReconnected">Runs after a lost connection comes back; notices sent meanwhile are lost.</param>
/// <param name="OnConnectionLost">
/// Runs when the connection is lost: with <see langword="true"/> while it is still trying to reconnect, and with
/// <see langword="false"/> when it has stopped for good.
/// </param>
public sealed record HackingPlugLiveHandlers(
    Func<Task> OnPlugsChanged,
    Func<Task> OnReconnected,
    Func<bool, Task> OnConnectionLost);
