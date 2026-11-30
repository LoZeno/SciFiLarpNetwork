using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

/// <summary>Creates substance types, rarities and substances through the public services.</summary>
internal sealed class SubstanceTestData(AdministratorAuthenticationFactory factory)
{
    public ISubstanceTypeService Types => factory.Services.GetRequiredService<ISubstanceTypeService>();

    public IRarityService Rarities => factory.Services.GetRequiredService<IRarityService>();

    public ISubstanceService Substances => factory.Services.GetRequiredService<ISubstanceService>();

    public ISubstanceImageService Images => factory.Services.GetRequiredService<ISubstanceImageService>();

    public ISubstanceCopyService Copies => factory.Services.GetRequiredService<ISubstanceCopyService>();

    public ISubstancePrintService Prints => factory.Services.GetRequiredService<ISubstancePrintService>();

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<SubstanceTypeSummary> TypeAsync(string name, SubstanceRole role) =>
        (await Types.CreateSubstanceTypeAsync(name, role, Token)).Value!;

    public async Task<RaritySummary> RarityAsync(string name = "Common") =>
        (await Rarities.CreateRarityAsync(name, Token)).Value!;

    /// <summary>The details of a valid substance of a new type with <paramref name="role"/> and a new rarity.</summary>
    public async Task<SubstanceDefinition> DefinitionAsync(string name, SubstanceRole role) =>
        Definition(name, (await TypeAsync($"Type of {name}", role)).SubstanceTypeId, (await RarityAsync($"Rarity of {name}")).RarityId);

    public static SubstanceDefinition Definition(string name, Guid substanceTypeId, Guid rarityId) =>
        new(name, substanceTypeId, rarityId, "A clear liquid.", "Heals two wounds.", 25, new DateOnly(2027, 5, 1),
            SubstanceUseMode.Ingestion, 3);

    public async Task<SubstanceResult<SubstanceSummary>> CreateAsync(SubstanceDefinition definition,
        params SubstanceIngredient[] ingredients) =>
        await Substances.CreateSubstanceAsync(new SubstanceCreation(definition, ingredients, null), Token);

    public async Task<SubstanceSummary> IngredientAsync(string name) =>
        (await CreateAsync(await DefinitionAsync(name, SubstanceRole.Ingredient))).Value!;

    public async Task<SubstanceSummary> SubstanceAsync(string name, SubstanceRole role = SubstanceRole.Medicine,
        params SubstanceIngredient[] ingredients) =>
        (await CreateAsync(await DefinitionAsync(name, role), ingredients)).Value!;

    public async Task<SubstanceSummary> ArchivedAsync(SubstanceSummary substance) =>
        (await Substances.ArchiveSubstanceAsync(substance.SubstanceId, Token)).Value!;
}
