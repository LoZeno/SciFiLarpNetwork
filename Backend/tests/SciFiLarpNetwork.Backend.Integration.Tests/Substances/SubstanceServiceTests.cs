using JasperFx;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Substances database")]
public sealed class SubstanceServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    private ISubstanceService Substances => data.Substances;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedSubstanceHasItsDetailsAndTheRoleOfItsType()
    {
        var definition = await data.DefinitionAsync("  Antidote  ", SubstanceRole.Medicine);

        var substance = (await data.CreateAsync(definition)).Value!;

        Assert.Equal(
            new SubstanceSummary(substance.SubstanceId, "Antidote", definition.SubstanceTypeId, SubstanceRole.Medicine,
                definition.RarityId, "A clear liquid.", "Heals two wounds.", 25, new DateOnly(2027, 5, 1),
                SubstanceUseMode.Ingestion, 3, 0, null, substance.Ingredients, false, 1),
            substance);
    }

    [Fact]
    public async Task DuplicateSubstanceNameIsRejectedIgnoringCase()
    {
        var first = await data.SubstanceAsync("Antidote");

        var result = await data.CreateAsync(SubstanceTestData.Definition("ANTIDOTE", first.SubstanceTypeId, first.RarityId));

        Assert.Equal(SubstanceOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ArchivedSubstanceNameIsStillTaken()
    {
        var archived = await data.ArchivedAsync(await data.SubstanceAsync("Antidote"));

        var result = await data.CreateAsync(SubstanceTestData.Definition("Antidote", archived.SubstanceTypeId, archived.RarityId));

        Assert.Equal(SubstanceOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task SubstanceMayShareAnItemsName()
    {
        var item = await new ItemTestData(factory).ItemAsync("Antidote");
        var type = await data.TypeAsync("Cure", SubstanceRole.Medicine);

        var result = await data.CreateAsync(SubstanceTestData.Definition("Antidote", type.SubstanceTypeId, item.RarityId));

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UnknownSubstanceTypeIsRejected()
    {
        var rarity = await data.RarityAsync();

        var result = await data.CreateAsync(SubstanceTestData.Definition("Antidote", Guid.NewGuid(), rarity.RarityId));

        Assert.Equal(SubstanceOutcome.UnknownSubstanceType, result.Outcome);
    }

    [Fact]
    public async Task ArchivedSubstanceTypeIsRejectedForANewSubstance()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);
        await data.Types.ArchiveSubstanceTypeAsync(definition.SubstanceTypeId, Token);

        var result = await data.CreateAsync(definition);

        Assert.Equal(SubstanceOutcome.SubstanceTypeArchived, result.Outcome);
    }

    [Fact]
    public async Task UnknownRarityIsRejected()
    {
        var type = await data.TypeAsync("Cure", SubstanceRole.Medicine);

        var result = await data.CreateAsync(SubstanceTestData.Definition("Antidote", type.SubstanceTypeId, Guid.NewGuid()));

        Assert.Equal(SubstanceOutcome.UnknownRarity, result.Outcome);
    }

    [Fact]
    public async Task ArchivedRarityIsRejectedForANewSubstance()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);
        await data.Rarities.ArchiveRarityAsync(definition.RarityId, Token);

        var result = await data.CreateAsync(definition);

        Assert.Equal(SubstanceOutcome.RarityArchived, result.Outcome);
    }

    [Fact]
    public async Task InvalidDetailsAreRejectedAndNothingIsSaved()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine) with { Efficacy = 1000 };

        await data.CreateAsync(definition);

        Assert.Equal(0, (await Substances.GetSubstancesAsync(new SubstanceQuery(null, null, true, 1), Token)).TotalCount);
    }

    [Fact]
    public async Task EditChangesTheDetails()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var definition = SubstanceTestData.Definition("Strong antidote", substance.SubstanceTypeId, substance.RarityId) with
        {
            UseMode = SubstanceUseMode.Injection,
            Efficacy = 9,
            ExpiresOn = new DateOnly(2001, 1, 1)
        };

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version, definition, Token);

        Assert.Equal(("Strong antidote", SubstanceUseMode.Injection, 9, new DateOnly(2001, 1, 1), 2L),
            (result.Value!.Name, result.Value.UseMode, result.Value.Efficacy, result.Value.ExpiresOn, result.Value.Version));
    }

    [Fact]
    public async Task EditMayChangeToATypeOfTheSameRole()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var other = await data.TypeAsync("Serum", SubstanceRole.Medicine);

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", other.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal(other.SubstanceTypeId, result.Value!.SubstanceTypeId);
    }

    [Fact]
    public async Task EditCannotChangeToATypeOfAnotherRole()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var toxin = await data.TypeAsync("Nerve agent", SubstanceRole.Toxin);

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", toxin.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal(SubstanceOutcome.DifferentRole, result.Outcome);
    }

    [Fact]
    public async Task EditMayKeepATypeArchivedSince()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await data.Types.ArchiveSubstanceTypeAsync(substance.SubstanceTypeId, Token);

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Field antidote", substance.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EditCannotMoveToAnArchivedRarity()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var rarity = await data.RarityAsync("Rare");
        await data.Rarities.ArchiveRarityAsync(rarity.RarityId, Token);

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", substance.SubstanceTypeId, rarity.RarityId), Token);

        Assert.Equal(SubstanceOutcome.RarityArchived, result.Outcome);
    }

    [Fact]
    public async Task StaleEditIsRejected()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Serum", substance.SubstanceTypeId, substance.RarityId), Token);

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Tonic", substance.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal(SubstanceOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task UnchangedEditKeepsTheVersion()
    {
        var substance = await data.SubstanceAsync("Antidote");

        var result = await Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", substance.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal(substance.Version, result.Value!.Version);
    }

    [Fact]
    public async Task SubstanceIsCreatedWithItsRecipe()
    {
        var salt = await data.IngredientAsync("Salt");

        var substance = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 2));

        Assert.Equal([new SubstanceIngredientSummary(salt.SubstanceId, "Salt", 2, false)], substance.Ingredients);
    }

    [Fact]
    public async Task IngredientCannotBeCreatedWithARecipe()
    {
        var salt = await data.IngredientAsync("Salt");

        var result = await data.CreateAsync(await data.DefinitionAsync("Brine", SubstanceRole.Ingredient),
            new SubstanceIngredient(salt.SubstanceId, 1));

        Assert.Equal(SubstanceOutcome.IngredientHasNoRecipe, result.Outcome);
    }

    [Fact]
    public async Task OnlyIngredientsCanGoIntoARecipe()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await data.CreateAsync(await data.DefinitionAsync("Serum", SubstanceRole.Medicine),
            new SubstanceIngredient(antidote.SubstanceId, 1));

        Assert.Equal(SubstanceOutcome.NotAnIngredient, result.Outcome);
    }

    [Fact]
    public async Task UnknownIngredientIsRejected()
    {
        var result = await data.CreateAsync(await data.DefinitionAsync("Antidote", SubstanceRole.Medicine),
            new SubstanceIngredient(Guid.NewGuid(), 1));

        Assert.Equal(SubstanceOutcome.UnknownIngredient, result.Outcome);
    }

    [Fact]
    public async Task ArchivedIngredientIsRejected()
    {
        var salt = await data.ArchivedAsync(await data.IngredientAsync("Salt"));

        var result = await data.CreateAsync(await data.DefinitionAsync("Antidote", SubstanceRole.Medicine),
            new SubstanceIngredient(salt.SubstanceId, 1));

        Assert.Equal(SubstanceOutcome.IngredientArchived, result.Outcome);
    }

    [Fact]
    public async Task SameRecipeAsAnotherSubstanceOfAnyRoleIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 2));

        var result = await data.CreateAsync(await data.DefinitionAsync("Poison", SubstanceRole.Toxin),
            new SubstanceIngredient(salt.SubstanceId, 2));

        Assert.Equal(SubstanceOutcome.DuplicateRecipe, result.Outcome);
    }

    [Fact]
    public async Task SameIngredientsWithOtherQuantitiesAreAllowed()
    {
        var salt = await data.IngredientAsync("Salt");
        await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 2));

        var result = await data.CreateAsync(await data.DefinitionAsync("Poison", SubstanceRole.Toxin),
            new SubstanceIngredient(salt.SubstanceId, 3));

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ManySubstancesMayHaveAnEmptyRecipe()
    {
        await data.SubstanceAsync("Antidote");

        var result = await data.CreateAsync(await data.DefinitionAsync("Poison", SubstanceRole.Toxin));

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RecipeIndexRejectsASecondSubstanceWithTheSameRecipe()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 2));
        var substanceId = Guid.NewGuid();
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        SubstanceIngredient[] ingredients = [new(salt.SubstanceId, 2)];
        session.Events.StartStream<SubstanceDocument>(substanceId, new SubstanceCreated(substanceId, "Serum", "SERUM",
            antidote.SubstanceTypeId, SubstanceRole.Medicine, antidote.RarityId, null, null, 0, null, SubstanceUseMode.Inert, 0,
            ingredients, SubstanceRecipes.Key(substanceId, ingredients), 0, null, DateTimeOffset.UtcNow));

        var exception = await Record.ExceptionAsync(() => session.SaveChangesAsync(Token));

        Assert.IsType<DocumentAlreadyExistsException>(exception);
    }

    [Fact]
    public async Task AddedIngredientIsListed()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 2, Token);

        Assert.Equal([new SubstanceIngredientSummary(salt.SubstanceId, "Salt", 2, false)], result.Value!.Ingredients);
    }

    [Fact]
    public async Task AddingToAnIngredientsRecipeIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var water = await data.IngredientAsync("Water");

        var result = await Substances.AddIngredientAsync(water.SubstanceId, water.Version, salt.SubstanceId, 1, Token);

        Assert.Equal(SubstanceOutcome.IngredientHasNoRecipe, result.Outcome);
    }

    [Fact]
    public async Task AddingAMedicineToARecipeIsRejected()
    {
        var serum = await data.SubstanceAsync("Serum");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, serum.SubstanceId, 1, Token);

        Assert.Equal(SubstanceOutcome.NotAnIngredient, result.Outcome);
    }

    [Fact]
    public async Task AddingAnIngredientAlreadyInTheRecipeIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 2, Token);

        Assert.Equal(SubstanceOutcome.IngredientAlreadyAdded, result.Outcome);
    }

    [Fact]
    public async Task AddingAnIngredientWithAZeroQuantityIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 0, Token);

        Assert.Equal(SubstanceOutcome.InvalidQuantity, result.Outcome);
    }

    [Fact]
    public async Task AddingMoreThanTheMaximumIngredientsIsRejected()
    {
        SubstanceIngredient[] ingredients = [];
        for (var index = 0; index < SubstanceRecipes.MaximumIngredients; index++)
        {
            ingredients = [.. ingredients, new((await data.IngredientAsync($"Ingredient {index}")).SubstanceId, 1)];
        }

        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, ingredients);
        var extra = await data.IngredientAsync("Extra");

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, extra.SubstanceId, 1, Token);

        Assert.Equal(SubstanceOutcome.TooManyIngredients, result.Outcome);
    }

    [Fact]
    public async Task AddingFromAStaleVersionIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");
        await Substances.UpdateSubstanceAsync(antidote.SubstanceId, antidote.Version,
            SubstanceTestData.Definition("Serum", antidote.SubstanceTypeId, antidote.RarityId), Token);

        var result = await Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 1, Token);

        Assert.Equal(SubstanceOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task AddingThatCopiesAnotherRecipeIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));
        var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);

        var result = await Substances.AddIngredientAsync(poison.SubstanceId, poison.Version, salt.SubstanceId, 1, Token);

        Assert.Equal(SubstanceOutcome.DuplicateRecipe, result.Outcome);
    }

    [Fact]
    public async Task ChangedQuantityIsListed()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));

        var result = await Substances.ChangeIngredientQuantityAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 5, Token);

        Assert.Equal([new SubstanceIngredientSummary(salt.SubstanceId, "Salt", 5, false)], result.Value!.Ingredients);
    }

    [Fact]
    public async Task ChangingTheQuantityOfAnIngredientNotInTheRecipeIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.ChangeIngredientQuantityAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 5, Token);

        Assert.Equal(SubstanceOutcome.NotInRecipe, result.Outcome);
    }

    [Fact]
    public async Task QuantityAboveTheMaximumIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));

        var result = await Substances.ChangeIngredientQuantityAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId,
            SubstanceRecipes.MaximumQuantity + 1, Token);

        Assert.Equal(SubstanceOutcome.InvalidQuantity, result.Outcome);
    }

    [Fact]
    public async Task RemovedIngredientIsNoLongerListed()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));

        var result = await Substances.RemoveIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, Token);

        Assert.Empty(result.Value!.Ingredients);
    }

    [Fact]
    public async Task RemovingAnIngredientNotInTheRecipeIsRejected()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.RemoveIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, Token);

        Assert.Equal(SubstanceOutcome.NotInRecipe, result.Outcome);
    }

    [Fact]
    public async Task ArchivedIngredientIsKeptAndMarked()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));
        await data.ArchivedAsync(salt);

        var result = await Substances.GetSubstanceAsync(antidote.SubstanceId, Token);

        Assert.Equal([new SubstanceIngredientSummary(salt.SubstanceId, "Salt", 1, true)], result!.Ingredients);
    }

    [Fact]
    public async Task ArchivedSubstanceIsMarkedArchived()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Substances.ArchiveSubstanceAsync(antidote.SubstanceId, Token);

        Assert.True(result.Value!.IsArchived);
    }

    [Fact]
    public async Task UnarchivedSubstanceIsListedAgain()
    {
        var antidote = await data.ArchivedAsync(await data.SubstanceAsync("Antidote"));

        await Substances.UnarchiveSubstanceAsync(antidote.SubstanceId, Token);

        Assert.Equal(1, (await Substances.GetSubstancesAsync(new SubstanceQuery(null, null, false, 1), Token)).TotalCount);
    }

    [Fact]
    public async Task ArchivingAnUnknownSubstanceIsNotFound()
    {
        var result = await Substances.ArchiveSubstanceAsync(Guid.NewGuid(), Token);

        Assert.Equal(SubstanceOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CloneGetsTheSourceDetailsAndPicture()
    {
        var source = await data.SubstanceAsync("Antidote");
        var withImage = (await data.Images.SetImageAsync(source.SubstanceId, source.Version, ItemTestImages.Png(), Token)).Value!;

        var clone = (await Substances.CreateSubstanceAsync(new SubstanceCreation(
            SubstanceTestData.Definition("Antidote copy", source.SubstanceTypeId, source.RarityId), [], source.SubstanceId), Token)).Value!;

        Assert.Equal(withImage.ImageId, clone.ImageId);
    }

    [Fact]
    public async Task CloneWithTheSameRecipeIsRejectedAsADuplicateRecipe()
    {
        var salt = await data.IngredientAsync("Salt");
        var source = await data.SubstanceAsync("Antidote", SubstanceRole.Medicine, new SubstanceIngredient(salt.SubstanceId, 1));

        var result = await Substances.CreateSubstanceAsync(new SubstanceCreation(
            SubstanceTestData.Definition("Antidote copy", source.SubstanceTypeId, source.RarityId),
            [new SubstanceIngredient(salt.SubstanceId, 1)], source.SubstanceId), Token);

        Assert.Equal(SubstanceOutcome.DuplicateRecipe, result.Outcome);
    }

    [Fact]
    public async Task CloneOfAnUnknownSubstanceIsRejected()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);

        var result = await Substances.CreateSubstanceAsync(new SubstanceCreation(definition, [], Guid.NewGuid()), Token);

        Assert.Equal(SubstanceOutcome.UnknownCloneSource, result.Outcome);
    }

    [Fact]
    public async Task SearchMatchesTheDescriptionIgnoringCase()
    {
        await data.SubstanceAsync("Antidote");
        await data.CreateAsync(await data.DefinitionAsync("Poison", SubstanceRole.Toxin) with { Description = "Smells of almonds." });

        var page = await Substances.GetSubstancesAsync(new SubstanceQuery("ALMONDS", null, false, 1), Token);

        Assert.Equal(["Poison"], page.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task FilterByTypeListsOnlyThatType()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        await data.SubstanceAsync("Poison", SubstanceRole.Toxin);

        var page = await Substances.GetSubstancesAsync(new SubstanceQuery(null, antidote.SubstanceTypeId, false, 1), Token);

        Assert.Equal(["Antidote"], page.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task FilterByRoleListsOnlyThatRole()
    {
        await data.SubstanceAsync("Antidote");
        await data.SubstanceAsync("Poison", SubstanceRole.Toxin);
        await data.IngredientAsync("Salt");

        var page = await Substances.GetSubstancesAsync(new SubstanceQuery(null, null, false, 1, SubstanceRole.Ingredient), Token);

        Assert.Equal(["Salt"], page.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task ArchivedSubstancesAreHiddenByDefault()
    {
        await data.SubstanceAsync("Antidote");
        await data.ArchivedAsync(await data.SubstanceAsync("Poison", SubstanceRole.Toxin));

        var page = await Substances.GetSubstancesAsync(new SubstanceQuery(null, null, false, 1), Token);

        Assert.Equal(["Antidote"], page.Substances.Select(substance => substance.Name));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task SubstancesAreListedByNameInPagesOfFiftyAndALaterPageIsTheLastOne(int pageNumber)
    {
        var type = await data.TypeAsync("Salt", SubstanceRole.Ingredient);
        var rarity = await data.RarityAsync();
        for (var index = 1; index <= 51; index++)
        {
            await data.CreateAsync(SubstanceTestData.Definition($"Ingredient {index:00}", type.SubstanceTypeId, rarity.RarityId));
        }

        var page = await Substances.GetSubstancesAsync(new SubstanceQuery(null, null, false, pageNumber), Token);

        Assert.Equal(("Ingredient 51", 2, 2, 51L),
            (string.Join(',', page.Substances.Select(substance => substance.Name)), page.PageNumber, page.PageCount, page.TotalCount));
    }

    [Fact]
    public async Task TypeArchivedBetweenReadAndCommitRejectsTheNewSubstance()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);

        var result = await CreateWhileAsync(definition, () => data.Types.ArchiveSubstanceTypeAsync(definition.SubstanceTypeId, Token));

        Assert.Equal(SubstanceOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task RarityArchivedBetweenReadAndCommitRejectsTheNewSubstance()
    {
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);

        var result = await CreateWhileAsync(definition, () => data.Rarities.ArchiveRarityAsync(definition.RarityId, Token));

        Assert.Equal(SubstanceOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task IngredientArchivedBetweenReadAndCommitRejectsTheNewSubstance()
    {
        var salt = await data.IngredientAsync("Salt");
        var definition = await data.DefinitionAsync("Antidote", SubstanceRole.Medicine);

        var result = await CreateWhileAsync(definition, () => Substances.ArchiveSubstanceAsync(salt.SubstanceId, Token),
            new SubstanceIngredient(salt.SubstanceId, 1));

        Assert.Equal(SubstanceOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentIdenticalRecipesNeverBothSucceed()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await factory.ResetAsync();
            var salt = await data.IngredientAsync("Salt");
            var antidote = await data.SubstanceAsync("Antidote");
            var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);
            var results = await factory.Clock.RaceAsync(
                () => Substances.AddIngredientAsync(antidote.SubstanceId, antidote.Version, salt.SubstanceId, 1, Token),
                () => Substances.AddIngredientAsync(poison.SubstanceId, poison.Version, salt.SubstanceId, 1, Token));

            Assert.Equal([SubstanceOutcome.Succeeded, SubstanceOutcome.DuplicateRecipe],
                results.Select(result => result.Outcome).Order());
        }
    }

    /// <summary>
    /// Holds the creation after its reads, at its first clock read, runs <paramref name="change"/> to completion, then
    /// lets the creation commit; so the change always commits between the creation's read and its commit.
    /// </summary>
    private async Task<SubstanceResult<SubstanceSummary>> CreateWhileAsync<T>(SubstanceDefinition definition,
        Func<Task<T>> change, params SubstanceIngredient[] ingredients)
    {
        using var hold = new Barrier(2);
        factory.Clock.FirstReadBarrier = hold;
        var creation = Task.Run(() => data.CreateAsync(definition, ingredients), Token);
        while (hold.ParticipantsRemaining == 2 && !creation.IsCompleted)
        {
            await Task.Delay(10, Token);
        }

        factory.Clock.FirstReadBarrier = null;
        Assert.False(creation.IsCompleted, "The creation finished before reading the clock.");
        await change();
        hold.SignalAndWait(TimeSpan.FromSeconds(10), Token);
        return await creation;
    }
}
