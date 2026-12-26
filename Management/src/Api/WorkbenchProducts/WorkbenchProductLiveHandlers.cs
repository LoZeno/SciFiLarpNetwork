namespace SciFiLarpNetwork.Management.Api.WorkbenchProducts;

/// <summary>What a screen does with the live workbench product updates.</summary>
/// <param name="OnProductsChanged">Runs after a product was made, printed, handed over or cancelled.</param>
/// <param name="OnReconnected">Runs after a lost connection comes back; notices sent meanwhile are lost.</param>
/// <param name="OnConnectionLost">
/// Runs when the connection is lost: with <see langword="true"/> while it is still trying to reconnect, and with
/// <see langword="false"/> when it has stopped for good.
/// </param>
public sealed record WorkbenchProductLiveHandlers(
    Func<Task> OnProductsChanged,
    Func<Task> OnReconnected,
    Func<bool, Task> OnConnectionLost);
