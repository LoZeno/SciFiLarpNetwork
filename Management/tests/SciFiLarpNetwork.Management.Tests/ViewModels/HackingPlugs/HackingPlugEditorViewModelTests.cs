using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

public sealed class HackingPlugEditorViewModelTests
{
    private static readonly string[] SentFields =
        ["kind", "level", "boostLevels", "ceilingDifficulty", "usageMode", "remainingUses"];

    private readonly FakeHackingPlugApi _api = new();

    [Fact]
    public async Task GuaranteeSendsOnlyItsOwnNumbers()
    {
        await CreateAsync(editor =>
        {
            editor.LevelText = " 4 ";
            editor.BoostLevelsText = "2";
            editor.CeilingText = "9";
        });

        Assert.Equal("guarantee 4 null null singleUse 1", SentValues("create-hacking-plug"));
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("1,5")]
    public async Task CommaAndPointAreBothTheDecimalSign(string text)
    {
        await CreateAsync(editor => FillBoost(editor, text));

        Assert.Equal("boost null 1.5 7 singleUse 1", SentValues("create-hacking-plug"));
    }

    [Fact]
    public async Task PermanentPlugSendsNoUses()
    {
        await CreateAsync(editor =>
        {
            FillBoost(editor, "2");
            editor.SelectedUsageMode = editor.UsageModes[2];
        });

        Assert.Equal("boost null 2 7 permanent null", SentValues("create-hacking-plug"));
    }

    [Theory]
    [InlineData("", "2", "7", "1", 0, "Enter a level of at least 1, as a whole number.")]
    [InlineData("1.5", "2", "7", "1", 0, "Enter a level of at least 1, as a whole number.")]
    [InlineData("1", "much", "7", "1", 1, "Enter how many levels the plug adds: a number above 0, with at most 2 decimals.")]
    [InlineData("1", "2", "", "1", 1, "Enter a ceiling difficulty of at least 1, as a whole number.")]
    [InlineData("1", "2", "7", "", 1, "Check the remaining uses. A new limited plug needs at least 2, a single-use plug has 1.")]
    public async Task UnreadableNumberIsNotSent(string level, string boost, string ceiling, string uses, int kind, string error)
    {
        var editor = await CreateAsync(editor =>
        {
            editor.SelectedKind = editor.Kinds[kind];
            editor.LevelText = level;
            editor.BoostLevelsText = boost;
            editor.CeilingText = ceiling;
            editor.RemainingUsesText = uses;
        });

        Assert.Equal((error, 0), (editor.ErrorMessage, _api.Submissions.Count));
    }

    [Fact]
    public async Task SavedPlugIsSentBackAsItIs()
    {
        AddUsedBoost();

        await EditAsync(_ => { });

        Assert.Equal("boost null 1.5 7 limited 1", SentValues("update-hacking-plug"));
    }

    [Theory]
    [InlineData(0, "1")]
    [InlineData(1, "")]
    public async Task AnotherModeStartsWithItsFullUses(int mode, string uses)
    {
        var editor = await CreateAsync(editor =>
        {
            editor.SelectedUsageMode = editor.UsageModes[2];
            editor.SelectedUsageMode = editor.UsageModes[mode];
        });

        Assert.Equal(uses, editor.RemainingUsesText);
    }

    [Fact]
    public async Task GoingBackToTheSavedModeKeepsTheUsesLeft()
    {
        AddUsedBoost();

        await EditAsync(editor =>
        {
            editor.SelectedUsageMode = editor.UsageModes[2];
            editor.SelectedUsageMode = editor.UsageModes[1];
        });

        Assert.Equal("boost null 1.5 7 limited 1", SentValues("update-hacking-plug"));
    }

    private static void FillBoost(HackingPlugEditorViewModel editor, string levels)
    {
        editor.SelectedKind = editor.Kinds[1];
        editor.BoostLevelsText = levels;
        editor.CeilingText = "7";
    }

    private void AddUsedBoost()
    {
        var plug = _api.Add("Booster");
        plug.Kind = "boost";
        plug.Level = null;
        plug.BoostLevels = 1.5m;
        plug.CeilingDifficulty = 7;
        plug.RemainingUses = 1;
    }

    private string SentValues(string action)
    {
        var body = _api.Sent(action);
        return string.Join(' ', SentFields
            .Select(field => body.GetProperty(field))
            .Select(value => value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()));
    }

    private Task<HackingPlugEditorViewModel> CreateAsync(Action<HackingPlugEditorViewModel> fill) =>
        SaveAsync(screen => screen.NewCommand, fill);

    private Task<HackingPlugEditorViewModel> EditAsync(Action<HackingPlugEditorViewModel> fill) =>
        SaveAsync(screen => screen.EditCommand, fill);

    private async Task<HackingPlugEditorViewModel> SaveAsync(
        Func<HackingPlugScreenViewModel, SciFiLarpNetwork.Management.ViewModels.AsyncCommand> open,
        Action<HackingPlugEditorViewModel> fill)
    {
        var dialogs = new FakeHackingPlugDialogs
        {
            OnEditor = editor =>
            {
                fill(editor);
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = new HackingPlugScreenViewModel(_api, new JsonLocalizer(), dialogs, "http://localhost/api", "en",
            FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        screen.SelectedPlug = screen.Plugs.FirstOrDefault();
        await open(screen).ExecuteAsync();
        return dialogs.LastEditor!;
    }
}
