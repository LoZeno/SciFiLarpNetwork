using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Planting a story through a bridge in a network at level 1, and changing it afterwards (SPEC-50).</summary>
[Collection("BreachNews database")]
public sealed class RemotePlantingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly PlantingTestData _planting = new(factory);
    private RemoteHackingTestData _data = null!;
    private NetworkSummary _network = null!;
    private SignedInCharacter _hacker = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _data = new RemoteHackingTestData(factory, _planting.Breaches);
        _hacker = await _data.SignedInAsync(hackingLevel: 3);
        _network = await _data.Breaches.NetworkAsync(level: 1);
        await _data.BridgeAsync(_network);
        await _data.OpenAsync(_hacker, _network);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlantingIsHarderByTheBonus()
    {
        Assert.Equal(5, await _data.DifficultyAsync(_hacker, _network.NetworkId, "plantedStory"));
    }

    [Fact]
    public async Task PlantedStoryIsNotHarderByTheBonus()
    {
        Assert.Equal(3, (await PlantedAsync()).HackingDifficulty);
    }

    [Fact]
    public async Task ChangingTheStoryThroughABridgeIsHarderByTheBonus()
    {
        var story = await PlantedAsync();

        Assert.Equal(5, await _data.DifficultyAsync(_hacker, story.StoryId, "newsStory"));
    }

    [Fact]
    public async Task ChangingTheStoryFromInsideTheNetworkHasItsOwnDifficulty()
    {
        var story = await PlantedAsync();
        var inside = await _data.Breaches.HackingAsync(await _data.Breaches.Challenges.HackerAsync("Vex"), _network);
        await _data.Breaches.WinAsync(inside, _network);

        Assert.Equal(3, await _data.DifficultyAsync(inside, story.StoryId, "newsStory"));
    }

    private async Task<NewsStoryDetails> PlantedAsync()
    {
        using var won = await _data.Breaches.Challenges.WinAsync(_hacker,
            await _data.Breaches.Challenges.StartedAsync(_hacker, _network.NetworkId, target: "plantedStory"));
        return await _planting.SavedAsync(hacker: _hacker);
    }
}
