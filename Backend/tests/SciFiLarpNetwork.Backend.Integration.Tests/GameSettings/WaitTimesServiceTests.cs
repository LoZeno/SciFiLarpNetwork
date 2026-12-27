using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

[Collection("GameSettings database")]
public sealed class WaitTimesServiceTests(AdministratorAuthenticationFactory factory)
    : GameSettingsServiceTestsBase<WaitTimes>(factory)
{
    protected override WaitTimes Defaults => WaitTimes.Default;

    protected override WaitTimes Changed { get; } = new(0, 600, 10, 20, 0, 600);

    protected override WaitTimes OtherwiseChanged { get; } = new(1, 2, 3, 4, 5, 6);

    protected override Guid StreamId => WaitTimesDocument.StreamId;

    protected override WaitTimes SavedBy(object storedEvent) => ((WaitTimesSaved)storedEvent).Values;

    [Fact]
    public async Task WaitOutsideTheLimitsIsRefused()
    {
        var result = await Settings.SaveAsync(0, Changed with { BiochemistryLabSeconds = 601 }, Token);

        Assert.Equal(GameSettingsOutcome.InvalidWaitTime, result.Outcome);
    }

    [Fact]
    public async Task RefusedWaitStoresNothing()
    {
        await Settings.SaveAsync(0, Changed with { BiochemistryLabSeconds = -1 }, Token);

        Assert.Empty(await Factory.LoadStreamEventsAsync(StreamId));
    }

    [Fact]
    public async Task DatabaseFailureIsReportedAsNotSaved()
    {
        Factory.NextCommit.FailNextSaveOf<WaitTimesSaved>(new NpgsqlException("The test made the database fail."));

        var result = await Settings.SaveAsync(0, Changed, Token);

        Assert.Equal(GameSettingsOutcome.PersistenceFailed, result.Outcome);
    }

    [Fact]
    public async Task DatabaseFailureIsLoggedWithTheSectionAndTheFailure()
    {
        Factory.NextCommit.FailNextSaveOf<WaitTimesSaved>(new NpgsqlException("The test made the database fail."));

        await Settings.SaveAsync(0, Changed, Token);

        Assert.Contains(Factory.LogMessages.Messages, message =>
            message.Contains(nameof(WaitTimes)) && message.Contains(StreamId.ToString()) && message.Contains(nameof(NpgsqlException)));
    }

    [Fact]
    public async Task SavingAnotherSectionDoesNotMakeThisOneStale()
    {
        await Factory.Services.GetRequiredService<IGameSettingsService<FailureUsesUpInputs>>()
            .SaveAsync(0, new FailureUsesUpInputs(true, true, true), Token);

        var result = await Settings.SaveAsync(0, Changed, Token);

        Assert.Equal(GameSettingsOutcome.Succeeded, result.Outcome);
    }
}
