using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

/// <summary>The levels that start at 1 with access alone: hacking (SPEC-26) and cybersecurity (WEBFORM-22).</summary>
[Collection("GameSettings database")]
public sealed class CharacterLevelTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly NetworkSignInTestData _data = new(factory);
    private readonly GameFlagTestData _gameFlags = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterGameFlagService Levels => factory.Services.GetRequiredService<ICharacterGameFlagService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AccessAloneIsLevelOne() =>
        Assert.Equal(1, await HackingLevelAsync(purchases: 1, GameFlag.AccessHacking));

    [Fact]
    public async Task EveryPurchaseOfAnImprovementAddsALevel() =>
        Assert.Equal(4, await HackingLevelAsync(purchases: 3, GameFlag.ImprovesHacking, GameFlag.AccessHacking));

    [Fact]
    public async Task SkillWithBothFlagsIsLevelTwo() =>
        Assert.Equal(2, await HackingLevelAsync(purchases: 1, GameFlag.AccessHacking, GameFlag.ImprovesHacking));

    [Fact]
    public async Task TwoImprovementsWithoutAccessGiveNoLevel() =>
        Assert.Null(await HackingLevelAsync(purchases: 2, GameFlag.ImprovesHacking));

    [Fact]
    public async Task AccessToCybersecurityGivesNoHackingLevel() =>
        Assert.Null(await HackingLevelAsync(purchases: 1, GameFlag.AccessCybersecurity));

    [Fact]
    public async Task UnknownCharacterHasNoLevel() =>
        Assert.Null(await Levels.GetLevelWithAccessAsync(Guid.NewGuid(), GameFlag.ImprovesHacking, Token));

    [Fact]
    public async Task FlagThatImprovesNothingHasNoLevel() =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            Levels.GetLevelWithAccessAsync(Guid.NewGuid(), GameFlag.AccessHacking, Token));

    /// <summary>The hacking level of a new character that bought one skill, with these flags, this many times.</summary>
    private async Task<int?> HackingLevelAsync(int purchases, params GameFlag[] flags)
    {
        var character = (await _data.SignedUpAsync()).Character.CharacterId;
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition("Technology", null, [], [], []), Token)).Value!;
        var skill = (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
            new SkillDefinition("Slicing", null, 0, true, false, [talent.TalentId], flags, [], [], []), Token)).Value!;
        await _gameFlags.SaveSkillsAsync(character, new CharacterSkillsDefinition(
            [talent.TalentId], [new SkillPurchase(skill.SkillId, talent.TalentId, purchases, null)]));
        return await Levels.GetLevelWithAccessAsync(character, GameFlag.ImprovesHacking, Token);
    }
}
