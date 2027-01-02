using System.Globalization;

namespace SciFiLarpNetwork.Backend.Database;

/// <summary>The options of 'parked'. Marten would answer any other with the help of its own command line.</summary>
internal static class ParkedOptions
{
    private static readonly string[] Switches = ["--replay", "--discard", "--all", "--yes"];
    private static readonly string[] Texts = ["--projection", "--identity"];
    private static readonly string[] Numbers = ["--oldest", "--wait"];

    public static bool AreValid(ReadOnlySpan<string> options) => options switch
    {
        [] => true,
        [var option, .. var rest] when Switches.Contains(option) => AreValid(rest),
        [var option, var value, .. var rest] when Texts.Contains(option) => !value.StartsWith('-') && AreValid(rest),
        [var option, var value, .. var rest] when Numbers.Contains(option) => IsNumber(value) && AreValid(rest),
        _ => false
    };

    private static bool IsNumber(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);
}
