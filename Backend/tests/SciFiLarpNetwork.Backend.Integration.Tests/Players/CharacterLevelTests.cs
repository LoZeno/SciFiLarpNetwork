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

    [Fact]
    public async Task EachOfManyCharactersHasTheLevelOfTheirOwnSkills()
    {
        var strong = await SkilledAsync("Kira", purchases: 3, GameFlag.AccessHacking, GameFlag.ImprovesHacking);
        var plain = await SkilledAsync("Vex", purchases: 1, GameFlag.AccessHacking);
        var without = await SkilledAsync("Dana", purchases: 2, GameFlag.ImprovesHacking);

        Assert.Equivalent(new Dictionary<Guid, int> { [strong] = 4, [plain] = 1 },
            await Levels.GetLevelsWithAccessAsync([strong, plain, without, Guid.NewGuid()], GameFlag.ImprovesHacking, Token),
            strict: true);
    }

    /// <summary>The hacking level of a new character that bought one skill, with these flags, this many times.</summary>
    private async Task<int?> HackingLevelAsync(int purchases, params GameFlag[] flags) =>
        await Levels.GetLevelWithAccessAsync(await SkilledAsync("Kira", purchases, flags), GameFlag.ImprovesHacking, Token);

    /// <summary>A new character that bought one skill of its own, with these flags, this many times.</summary>
    private async Task<Guid> SkilledAsync(string name, int purchases, params GameFlag[] flags)
    {
        var character = (await _data.SignedUpAsync(name)).Character.CharacterId;
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition($"Technology of {name}", null, [], [], []), Token)).Value!;
        var skill = (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
            new SkillDefinition($"Slicing of {name}", null, 0, true, false, [talent.TalentId], flags, [], [], []), Token)).Value!;
        await _gameFlags.SaveSkillsAsync(character, new CharacterSkillsDefinition(
            [talent.TalentId], [new SkillPurchase(skill.SkillId, talent.TalentId, purchases, null)]));
        return character;
    }
}
