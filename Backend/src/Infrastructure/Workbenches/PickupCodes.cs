using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// The codes players show to collect a product. A code is short because an administrator checks it against one product;
/// it opens nothing on its own.
/// </summary>
internal static class PickupCodes
{
    private static readonly GroupedCodeText Text = new(6);

    public static string Create() => Text.Create();

    /// <returns>The code as stored, or <see langword="null"/> when <paramref name="input"/> is not written like one.</returns>
    public static string? Normalize(string? input) => Text.Normalize(input);
}
