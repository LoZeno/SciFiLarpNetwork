using Avalonia;

namespace SciFiLarpNetwork.Management;

internal static class Program
{
    /// <summary>
    /// Windows clipboard and other OLE calls need a single-threaded apartment on the UI thread; top-level statements
    /// cannot carry the attribute, so without it copying fails with CO_E_NOTINITIALIZED.
    /// </summary>
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilderConfiguration.Build()
            .StartWithClassicDesktopLifetime(args);
}
