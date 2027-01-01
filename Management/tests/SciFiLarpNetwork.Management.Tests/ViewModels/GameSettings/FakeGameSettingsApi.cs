using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Common.Localization;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

/// <summary>In-memory game settings that answer with the same Siren shape and version check as the backend.</summary>
internal sealed class FakeGameSettingsApi : IManagementApiClient
{
    public const string SettingsHref = "/api/v1/game-settings";
    private const string PreviewHref = $"{SettingsHref}/hacking/preview";
    private readonly JsonLocalizer _localizer = new(new LocalizationCatalog());

    public bool CanWrite { get; init; } = true;

    public FakeGameSettingsSection WaitTimes { get; } = new("wait-times", "gameSettings.waitTimes", new JsonObject
    {
        ["medicalAnalysisSeconds"] = 30,
        ["medicalChemistryLabSeconds"] = 45,
        ["biochemistryLabSeconds"] = 45,
        ["technicalWorkbenchSeconds"] = 45,
        ["itemIdentificationSeconds"] = 5,
        ["substanceIdentificationSeconds"] = 5
    });

    public FakeGameSettingsSection FailureUsesUpInputs { get; } = new(
        "failure-uses-up-inputs", "gameSettings.failureUsesUpInputs", new JsonObject
        {
            ["medicalChemistryLab"] = false,
            ["biochemistryLab"] = false,
            ["technicalWorkbench"] = false
        });

    public FakeGameSettingsSection OpenToEveryone { get; } = new(
        "open-to-everyone", "gameSettings.openToEveryone", new JsonObject
        {
            ["substanceIdentification"] = false,
            ["toxinIdentification"] = false,
            ["medicalAnalysis"] = false,
            ["medicalChemistryLab"] = false,
            ["biochemistryLab"] = false,
            ["technicalWorkbench"] = false
        });

    public FakeGameSettingsSection Hacking { get; } = new(
        "hacking",
        "gameSettings.hacking",
        new JsonObject
        {
            ["penaltyCharacterCount"] = 0,
            ["maxKeystrokesPerSecond"] = 3,
            ["requiredHitsBase"] = 4,
            ["requiredHitsPerDifficulty"] = 1,
            ["durationBaseSeconds"] = 44,
            ["durationSecondsPerLevel"] = 12,
            ["cooldownSecondsPerDifficulty"] = 120,
            ["encryptionSecondsPerLevel"] = 30,
            ["encryptionGroupPercent"] = 50,
            ["limitsEncryptionTime"] = true,
            ["longestEncryptionMinutes"] = 15,
            ["encryptionMinimumItems"] = 10,
            ["alertIntervalMinutes"] = 3,
            ["alertChancePerLevel"] = 10,
            ["minimumPlantingLevel"] = 3,
            ["plantingBonus"] = 2,
            ["plantedStoryHours"] = 4,
            ["remoteDifficultyBonus"] = 2,
            ["showLevelsToHackers"] = false
        },
        new JsonObject
        {
            ["penaltyCharacterCount"] = Limits(0, 31),
            ["maxKeystrokesPerSecond"] = Limits(1, 20),
            ["requiredHitsBase"] = Limits(0, 50),
            ["requiredHitsPerDifficulty"] = Limits(0, 20),
            ["durationBaseSeconds"] = Limits(0, 600),
            ["durationSecondsPerLevel"] = Limits(0, 120),
            ["cooldownSecondsPerDifficulty"] = Limits(0, 900),
            ["encryptionSecondsPerLevel"] = Limits(0, 300),
            ["encryptionGroupPercent"] = Limits(1, 99),
            ["longestEncryptionMinutes"] = Limits(1, 240),
            ["encryptionMinimumItems"] = Limits(1, 200),
            ["alertIntervalMinutes"] = Limits(1, 60),
            ["alertChancePerLevel"] = Limits(0, 100),
            ["minimumPlantingLevel"] = Limits(1, 20),
            ["plantingBonus"] = Limits(0, 10),
            ["plantedStoryHours"] = Limits(1, 72),
            ["remoteDifficultyBonus"] = Limits(0, 10)
        });

    /// <summary>Holds back the answer to every preview asked for while it is set.</summary>
    public TaskCompletionSource? PreviewGate { get; set; }

    /// <summary>One-shot failure for the next preview.</summary>
    public Exception? NextPreviewFailure { get; set; }

    public int PreviewCount { get; private set; }

    /// <summary>One-shot failure for the next save.</summary>
    public Exception? NextSaveFailure { get; set; }

    /// <summary>One-shot failure for the next read of the settings.</summary>
    public Exception? NextLoadFailure { get; set; }

    private FakeGameSettingsSection[] Sections => [WaitTimes, FailureUsesUpInputs, OpenToEveryone, Hacking];

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        if (href.StartsWith(SettingsHref, StringComparison.Ordinal) && NextLoadFailure is { } failure)
        {
            NextLoadFailure = null;
            return Task.FromException<SirenEntity>(failure);
        }

        return !href.StartsWith(SettingsHref, StringComparison.Ordinal)
            ? Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound))
            : href == SettingsHref
            ? Task.FromResult(new SirenEntity
            {
                Class = ["game-settings"],
                Entities = [.. Sections.Select(section => new SirenSubEntity { Rel = ["item"], Href = section.Href })]
            })
            : Task.FromResult(Entity(Sections.Single(section => section.Href == href), locale));
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        if (action.Href == PreviewHref)
        {
            return PreviewAsync(body!.Value);
        }

        if (NextSaveFailure is { } failure)
        {
            NextSaveFailure = null;
            return Task.FromException<SirenEntity>(failure);
        }

        var section = Sections.Single(candidate => candidate.Href == action.Href);
        var values = JsonNode.Parse(body!.Value.GetRawText())!.AsObject();
        values.Remove("version", out var version);
        if (version!.GetValue<long>() != section.Version)
        {
            return Task.FromException<SirenEntity>(new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict));
        }

        section.Save(values);
        return Task.FromResult(Entity(section, locale));
    }

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = JsonSerializer.SerializeToElement(new { title = "Administration" }) },
            [
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.GameSettings], Href = SettingsHref, Title = "Game settings" },
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.CardTemplates], Href = "/api/v1/card-templates", Title = "Card templates" }
            ]));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake prints no files."));

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    private static JsonObject Limits(int minimum, int maximum) => new() { ["minimum"] = minimum, ["maximum"] = maximum };

    /// <summary>Two rows, enough to tell values apart; the real formulas are tested in the backend.</summary>
    private async Task<SirenEntity> PreviewAsync(JsonElement values)
    {
        PreviewCount++;
        if (PreviewGate is { } gate)
        {
            await gate.Task;
        }

        if (NextPreviewFailure is { } failure)
        {
            NextPreviewFailure = null;
            throw failure;
        }

        return new SirenEntity
        {
            Class = ["hacking-preview"],
            Properties = JsonSerializer.SerializeToElement(new
            {
                rows = Enumerable.Range(1, 2).Select(level => new
                {
                    level,
                    requiredHits = Number("requiredHitsBase") + level,
                    cooldownSeconds = Number("cooldownSecondsPerDifficulty") * level,
                    durationSeconds = Number("durationBaseSeconds") + (Number("durationSecondsPerLevel") * level),
                    encryptionKeys = 90 * level,
                    shortestEncryptionSeconds = 30 * level,
                    smallFolderSeconds = 150 * level,
                    largeFolderSeconds = 750 * level
                })
            })
        };

        int Number(string setting) => values.GetProperty(setting).GetInt32();
    }

    private SirenEntity Entity(FakeGameSettingsSection section, string locale) =>
        new()
        {
            Class = ["game-settings-section"],
            Properties = JsonSerializer.SerializeToElement(new
            {
                title = _localizer.Translate(section.TitleKey, locale),
                description = _localizer.Translate($"{section.TitleKey}Hint", locale),
                version = section.Version,
                values = section.Values,
                defaults = section.Defaults,
                limits = section.Limits
            }),
            Actions =
            [
                .. CanWrite
                    ? [new SirenAction { Name = "save-game-settings", Href = section.Href, Method = "PUT", Type = "application/json" }]
                    : Array.Empty<SirenAction>(),
                .. section == Hacking
                    ? [new SirenAction { Name = "preview-hacking-settings", Href = PreviewHref, Method = "POST", Type = "application/json" }]
                    : Array.Empty<SirenAction>()
            ]
        };
}
