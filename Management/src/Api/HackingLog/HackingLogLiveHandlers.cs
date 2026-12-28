namespace SciFiLarpNetwork.Management.Api.HackingLog;

/// <summary>What a screen does with the live hacking log updates.</summary>
/// <param name="OnEntriesAdded">Runs after new entries were written to the log.</param>
/// <param name="OnReconnected">Runs after a lost connection comes back; notices sent meanwhile are lost.</param>
/// <param name="OnConnectionLost">
/// Runs when the connection is lost: with <see langword="true"/> while it is still trying to reconnect, and with
/// <see langword="false"/> when it has stopped for good.
/// </param>
public sealed record HackingLogLiveHandlers(
    Func<Task> OnEntriesAdded,
    Func<Task> OnReconnected,
    Func<bool, Task> OnConnectionLost);
