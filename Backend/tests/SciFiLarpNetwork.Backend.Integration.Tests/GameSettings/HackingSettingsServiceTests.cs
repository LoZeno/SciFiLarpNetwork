using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

[Collection("GameSettings database")]
public sealed class HackingSettingsServiceTests(AdministratorAuthenticationFactory factory)
    : GameSettingsServiceTestsBase<HackingSettings>(factory)
{
    protected override HackingSettings Defaults => HackingSettings.Default;

    protected override HackingSettings Changed { get; } = new(31, 20, 50, 20, 600, 120, 900, 300, 99, false, 240, 200, 60, 100, 20, 10, 72, 10, true);

    protected override HackingSettings OtherwiseChanged { get; } = new(1, 2, 3, 4, 5, 6, 7, 8, 9, true, 10, 11, 12, 13, 14, 10, 15, 5, false);

    protected override Guid StreamId => HackingSettingsDocument.StreamId;

    protected override HackingSettings SavedBy(object storedEvent) => ((HackingSettingsSaved)storedEvent).Values;

    [Fact]
    public async Task SettingOutsideItsLimitsIsRefused()
    {
        var result = await Settings.SaveAsync(0, Changed with { PenaltyCharacterCount = 32 }, Token);

        Assert.Equal(GameSettingsOutcome.InvalidHackingSetting, result.Outcome);
    }

    [Fact]
    public async Task RefusedSettingStoresNothing()
    {
        await Settings.SaveAsync(0, Changed with { MaxKeystrokesPerSecond = 0 }, Token);

        Assert.Empty(await Factory.LoadStreamEventsAsync(StreamId));
    }
}
