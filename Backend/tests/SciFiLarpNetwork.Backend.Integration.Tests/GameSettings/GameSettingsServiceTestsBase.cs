using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

/// <summary>The SPEC-55 rules that every section of the game settings follows, run once for each section.</summary>
public abstract class GameSettingsServiceTestsBase<TValues>(AdministratorAuthenticationFactory factory) : IAsyncLifetime
    where TValues : class
{
    protected AdministratorAuthenticationFactory Factory => factory;

    protected IGameSettingsService<TValues> Settings =>
        factory.Services.GetRequiredService<IGameSettingsService<TValues>>();

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected abstract TValues Defaults { get; }

    protected abstract TValues Changed { get; }

    protected abstract TValues OtherwiseChanged { get; }

    protected abstract Guid StreamId { get; }

    /// <summary>The values that a stored event of the section saved.</summary>
    protected abstract TValues SavedBy(object storedEvent);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task DefaultsAreInForceBeforeAnySave() =>
        Assert.Equal(new GameSettingsSection<TValues>(Defaults, 0), await Settings.GetAsync(Token));

    [Fact]
    public async Task ReadingTheDefaultsStoresNothing()
    {
        await Settings.GetAsync(Token);

        Assert.Empty(await factory.LoadStreamEventsAsync(StreamId));
    }

    [Fact]
    public async Task SavedValuesAreInForce()
    {
        await Settings.SaveAsync(0, Changed, Token);

        Assert.Equal(new GameSettingsSection<TValues>(Changed, 1), await Settings.GetAsync(Token));
    }

    [Fact]
    public async Task SaveReturnsTheSavedSection()
    {
        var result = await Settings.SaveAsync(0, Changed, Token);

        Assert.Equal(new GameSettingsSection<TValues>(Changed, 1), result.Value);
    }

    [Fact]
    public async Task RestoringTheDefaultsKeepsTheHistory()
    {
        await Settings.SaveAsync(0, Changed, Token);
        await Settings.SaveAsync(1, Defaults, Token);

        var events = await factory.LoadStreamEventsAsync(StreamId);

        Assert.Equal([Changed, Defaults], events.Select(stored => SavedBy(stored.Data)));
    }

    [Fact]
    public async Task SaveOnAStaleVersionIsRefused()
    {
        await Settings.SaveAsync(0, Changed, Token);

        var result = await Settings.SaveAsync(0, OtherwiseChanged, Token);

        Assert.Equal(GameSettingsOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task RefusedSaveKeepsTheFirstChange()
    {
        await Settings.SaveAsync(0, Changed, Token);
        await Settings.SaveAsync(0, OtherwiseChanged, Token);

        Assert.Equal(new GameSettingsSection<TValues>(Changed, 1), await Settings.GetAsync(Token));
    }

    [Fact]
    public async Task SaveOnAVersionThatDoesNotExistYetIsRefused()
    {
        var result = await Settings.SaveAsync(3, Changed, Token);

        Assert.Equal(GameSettingsOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentFirstSavesKeepExactlyOne()
    {
        var results = await factory.Clock.RaceAsync(
            () => Settings.SaveAsync(0, Changed, Token),
            () => Settings.SaveAsync(0, OtherwiseChanged, Token));

        Assert.Equal(
            [GameSettingsOutcome.Succeeded, GameSettingsOutcome.StaleVersion],
            results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task ConcurrentLaterSavesKeepExactlyOne()
    {
        await Settings.SaveAsync(0, Changed, Token);

        var results = await factory.Clock.RaceAsync(
            () => Settings.SaveAsync(1, Defaults, Token),
            () => Settings.SaveAsync(1, OtherwiseChanged, Token));

        Assert.Equal(
            [GameSettingsOutcome.Succeeded, GameSettingsOutcome.StaleVersion],
            results.Select(result => result.Outcome).Order());
    }
}
