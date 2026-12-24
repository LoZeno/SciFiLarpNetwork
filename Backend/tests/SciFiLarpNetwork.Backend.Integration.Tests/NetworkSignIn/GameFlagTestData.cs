using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Gives characters game flags: with a skill, or by opening a feature to everyone (SPEC-55).</summary>
internal sealed class GameFlagTestData(AdministratorAuthenticationFactory factory)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterSkillService CharacterSkills => factory.Services.GetRequiredService<ICharacterSkillService>();

    private ISkillService Skills => factory.Services.GetRequiredService<ISkillService>();

    /// <param name="version">The version of the switches before this change; 0 while nobody saved them.</param>
    public async Task SaveOpenToEveryoneAsync(long version, OpenToEveryone switches)
    {
        var result = await factory.Services.GetRequiredService<IGameSettingsService<OpenToEveryone>>()
            .SaveAsync(version, switches, Token);
        if (result.Outcome != GameSettingsOutcome.Succeeded)
        {
            throw new InvalidOperationException(result.Outcome.ToString());
        }
    }

    public async Task<SkillSummary> CreateSkillAsync(GameFlag gameFlag, params Guid[] talentIds) =>
        (await Skills.CreateSkillAsync(
            new SkillDefinition("Slicing", null, 0, false, false, talentIds, [gameFlag], [], [], []), Token)).Value!;

    /// <summary>Creates a skill with the flag, in a new talent, and buys it for the character.</summary>
    public async Task<SkillSummary> BuySkillAsync(Guid characterId, GameFlag gameFlag)
    {
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition("Technology", null, [], [], []), Token)).Value!;
        var skill = await CreateSkillAsync(gameFlag, talent.TalentId);
        await SaveSkillsAsync(characterId, new CharacterSkillsDefinition(
            [talent.TalentId], [new SkillPurchase(skill.SkillId, talent.TalentId, 1, null)]));
        return skill;
    }

    public async Task SaveSkillsAsync(Guid characterId, CharacterSkillsDefinition definition)
    {
        var current = (await CharacterSkills.GetCharacterSkillsAsync(characterId, Token))!;
        var result = await CharacterSkills.SaveCharacterSkillsAsync(characterId, current.Version, definition, Token);
        if (result.Outcome != RosterOutcome.Succeeded)
        {
            throw new InvalidOperationException(result.Outcome.ToString());
        }
    }
}
