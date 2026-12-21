using System.Text.Json;
using Jint;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

/// <summary>
/// The toolbar finds marks with its own parser (SPEC-57), while the server's Markdig pipeline alone decides what is shown.
/// Over every text of the toolbar's shared cases, before and after a press, both must read the same bold and italic
/// phrases, with the same letters in each.
/// </summary>
public sealed class ToolbarParserAgreementTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<Engine> Toolbar = new(LoadToolbar);
    private static readonly Lock ToolbarGate = new();

    public static TheoryData<string> SharedTexts => [.. LoadSharedTexts()];

    [Theory]
    [MemberData(nameof(SharedTexts))]
    public void TheToolbarParserAndMarkdigReadTheSameEmphasis(string text) =>
        Assert.Equal(MarkdigEmphasis(text), ToolbarEmphasis(text));

    private static List<EmphasisReading> MarkdigEmphasis(string text) =>
    [
        .. ContentMarkdown.Parse(text).Descendants<EmphasisInline>().Select(emphasis => new EmphasisReading(
            emphasis.DelimiterCount == 2,
            string.Concat(emphasis.Descendants<Inline>().SelectMany(ShownLetters)))),
    ];

    private static IEnumerable<char> ShownLetters(Inline inline) => inline switch
    {
        LiteralInline literal => literal.Content.ToString().Where(char.IsLetterOrDigit),
        CodeInline code => code.Content.Where(char.IsLetterOrDigit),
        _ => [],
    };

    private static List<EmphasisReading> ToolbarEmphasis(string text)
    {
        lock (ToolbarGate)
        {
            var engine = Toolbar.Value;
            engine.SetValue("text", text);
            var json = engine.Evaluate("JSON.stringify(MarkdownActions.readEmphasis(text))").AsString();
            return JsonSerializer.Deserialize<List<EmphasisReading>>(json, JsonOptions) ?? [];
        }
    }

    private static Engine LoadToolbar()
    {
        var engine = new Engine(options => options.Strict());
        engine.Execute(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "markdown-actions.js")));
        return engine;
    }

    private static List<string> LoadSharedTexts()
    {
        using var cases = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "markdown-actions-cases.json")));
        return cases.RootElement.EnumerateArray()
            .SelectMany(toolbarCase => (string[])[
                toolbarCase.GetProperty("text").GetString()!,
                toolbarCase.GetProperty("expected").GetProperty("text").GetString()!])
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private sealed record EmphasisReading(bool Bold, string Letters);
}
