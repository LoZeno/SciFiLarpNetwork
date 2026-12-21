using Jint;
using Jint.Native;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>
/// Runs the toolbar library shared with the web client (SPEC-57), bundled into this assembly, with Jint. It runs only
/// that bundled file, never text from a user or the network as code. A Jint engine serves one caller at a time.
/// </summary>
internal static class MarkdownToolbarScript
{
    private const string ResourceName = "SciFiLarpNetwork.Management.MarkdownActions.markdown-actions.js";

    /// <summary>Deep enough for real texts, and far from the end of a thread's stack, which would end the application.</summary>
    private const int DeepestCall = 200;

    private static readonly TimeSpan LongestPress = TimeSpan.FromSeconds(10);

    private static readonly Lazy<(Engine Engine, JsValue Press)> Library = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lock Gate = new();

    /// <summary>Loads the library on a background thread, so that the first button press does not wait for it.</summary>
    public static Task PreloadAsync() => Task.Run(() => Library.Value);

    public static ContentBodyEdit Press(string button, string text, int selectionStart, int selectionEnd)
    {
        var (engine, press) = Library.Value;
        lock (Gate)
        {
            var selection = new JsObject(engine);
            selection.Set("text", text);
            selection.Set("start", selectionStart);
            selection.Set("end", selectionEnd);
            var result = engine.Invoke(press, button, selection).AsObject();
            return new ContentBodyEdit(
                result.Get("text").AsString(),
                (int)result.Get("start").AsNumber(),
                (int)result.Get("end").AsNumber());
        }
    }

    private static (Engine, JsValue) Load()
    {
        using var stream = typeof(MarkdownToolbarScript).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);
        var engine = new Engine(options =>
        {
            options.Strict();
            options.Constraints.MaxExecutionStackCount = DeepestCall;
            options.TimeoutInterval(LongestPress);
        });
        engine.Execute(reader.ReadToEnd());
        return (engine, engine.GetValue("MarkdownActions").AsObject().Get("press"));
    }
}
