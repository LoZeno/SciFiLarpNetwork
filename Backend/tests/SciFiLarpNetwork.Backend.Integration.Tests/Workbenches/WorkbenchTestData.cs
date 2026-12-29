using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Characters at one workbench, recipes, cards and products, and the requests a player and a game master send.</summary>
internal sealed class WorkbenchTestData(AdministratorAuthenticationFactory factory, TestedLab? testedLab = null)
{
    public const string MyProductsPath = "/local/api/v1/device/workbench-products";
    public const string ProductsPath = "/local/api/v1/workbench-products";

    public static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(45);

    private readonly TestedLab lab = testedLab ?? TestedLab.Biochemistry;

    private HttpClient? client;
    private string? administratorToken;

    public string ScreenPath => lab.ScreenPath;

    public ContactsTestData Characters { get; private init; } = new(factory);

    public GameFlagTestData GameFlags { get; } = new(factory);

    public SubstanceTestData Substances { get; private init; } = new(factory);

    public ItemTestData Items { get; private init; } = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private HttpClient Client => client ??= CreateClient(factory);

    /// <summary>The same characters, substances, items and cards, used at another lab.</summary>
    public WorkbenchTestData At(TestedLab otherLab) =>
        new(factory, otherLab) { Characters = Characters, Substances = Substances, Items = Items };

    /// <summary>A signed-in character with access to the lab, and with that many skills that improve it.</summary>
    public async Task<SignedInCharacter> SpecialistAsync(int level = 0)
    {
        var character = await Characters.SignedInAsync();
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition("Science", null, [], [], []), Token)).Value!;
        List<SkillPurchase> purchases =
            [new((await SkillAsync("Lab access", lab.AccessFlag, talent.TalentId)).SkillId, talent.TalentId, 1, null)];
        if (level > 0)
        {
            var improvement = await SkillAsync("Lab practice", lab.ImprovementFlag, talent.TalentId);
            purchases.Add(new SkillPurchase(improvement.SkillId, talent.TalentId, level, null));
        }

        await GameFlags.SaveSkillsAsync(character.Summary.CharacterId, new CharacterSkillsDefinition([talent.TalentId], purchases));
        return character;
    }

    public Task LoseSkillsAsync(SignedInCharacter character) =>
        GameFlags.SaveSkillsAsync(character.Summary.CharacterId, new CharacterSkillsDefinition([], []));

    /// <summary>An ingredient and a product made from <paramref name="quantity"/> of it.</summary>
    public async Task<Recipe> RecipeAsync(string name = "Venom", SubstanceRole role = SubstanceRole.Toxin, int quantity = 2,
        int level = 0)
    {
        var ingredient = await Substances.IngredientAsync($"Base of {name}");
        var definition = (await Substances.DefinitionAsync(name, role)) with { RecipeLevel = level };
        var product = (await Substances.CreateAsync(
            definition, new SubstanceIngredient(ingredient.SubstanceId, quantity))).Value!;
        return new Recipe(product, ingredient, quantity);
    }

    /// <summary>A component and an item made from <paramref name="quantity"/> of it.</summary>
    public async Task<ItemRecipe> ItemRecipeAsync(string name = "Scanner", int quantity = 2, int level = 0,
        bool makesEmptyDatapad = false)
    {
        var component = await Items.ItemAsync($"Part of {name}");
        var definition = await Items.DefinitionAsync(name) with { RecipeLevel = level, MakesEmptyDatapad = makesEmptyDatapad };
        var product = (await Items.CreateAsync(definition, new ItemComponent(component.ItemId, quantity))).Value!;
        return new ItemRecipe(product, component, quantity);
    }

    /// <summary>The cards that make a new product of the lab.</summary>
    public async Task<Guid[]> CardsForANewProductAsync(string name = "Prototype", int level = 0) =>
        lab.Role is { } role
            ? await CardsForAsync(await RecipeAsync(name, role, level: level))
            : await CardsForAsync(await ItemRecipeAsync(name, level: level));

    /// <summary>One card that goes on the lab's bench and makes nothing by itself.</summary>
    public async Task<Guid[]> UselessCardAsync()
    {
        var name = $"Scrap of {lab.Workbench}";
        return lab.Role is null
            ? await CardsAsync(await Items.ItemAsync(name), 1)
            : await CardsAsync(await Substances.IngredientAsync(name), 1);
    }

    public async Task<Guid[]> CardsAsync(ItemSummary item, int count) =>
    [
        .. (await Items.Prints.PrintAsync(Guid.NewGuid(), [item.ItemId], count, Token)).Value!.Cards
            .Select(card => Guid.Parse(card.QrCode))
    ];

    public async Task<Guid[]> CardsForAsync(ItemRecipe recipe) => await CardsAsync(recipe.Component, recipe.Quantity);

    public async Task<Guid[]> CardsAsync(SubstanceSummary substance, int count) =>
        [.. (await PrintedCodesAsync(substance, count)).Select(Guid.Parse)];

    public async Task<string[]> PrintedCodesAsync(SubstanceSummary substance, int count = 1) =>
    [
        .. (await Substances.Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], count, Token)).Value!.Cards
            .Select(card => card.QrCode)
    ];

    public async Task<Guid[]> CardsForAsync(Recipe recipe) => await CardsAsync(recipe.Ingredient, recipe.Quantity);

    public async Task<IReadOnlyList<bool>> AreActiveAsync(params Guid[] cardIds)
    {
        var states = new List<bool>();
        foreach (var cardId in cardIds)
        {
            states.Add((await Substances.Copies.GetCopyAsync(cardId, Token))?.IsActive
                       ?? (await Items.Copies.GetCopyAsync(cardId, Token))!.IsActive);
        }

        return states;
    }

    public Task UseUpAsync(Guid cardId) => Substances.Copies.DeactivateCopyAsync(cardId, Token);

    public async Task SaveWaitAsync(int seconds, long version = 0) =>
        Assert.Equal(GameSettingsOutcome.Succeeded,
            (await factory.Services.GetRequiredService<IGameSettingsService<WaitTimes>>()
                .SaveAsync(version, lab.WithWait(seconds), Token)).Outcome);

    public async Task SaveFailureUsesUpAsync(bool usesUp, long version = 0) =>
        Assert.Equal(GameSettingsOutcome.Succeeded,
            (await factory.Services.GetRequiredService<IGameSettingsService<FailureUsesUpInputs>>()
                .SaveAsync(version, lab.WithFailureSwitch(usesUp), Token)).Outcome);

    public Task<HttpResponseMessage> ReadCardAsync(SignedInCharacter character, string? code, params Guid[] benchCardIds) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{ScreenPath}/cards", new { code, benchCardIds });

    public Task<HttpResponseMessage> StartAsync(SignedInCharacter character, Guid[] cardIds, Guid? requestId = null,
        bool sawFailureWarning = true) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{ScreenPath}/attempts",
            new { requestId = requestId ?? Guid.NewGuid(), cardIds, sawFailureWarning });

    public async Task<Guid> StartedAsync(SignedInCharacter character, Guid[] cardIds, Guid? requestId = null)
    {
        using var response = await StartAsync(character, cardIds, requestId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("attemptId").GetGuid();
    }

    public Task<HttpResponseMessage> AskAsync(SignedInCharacter character, Guid attemptId) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{ScreenPath}/attempts/{attemptId:D}/result");

    public Task<HttpResponseMessage> LeaveAsync(SignedInCharacter character, Guid attemptId) =>
        Characters.SendAsync(character, HttpMethod.Delete, $"{ScreenPath}/attempts/{attemptId:D}");

    public async Task<string?> OutcomeAsync(SignedInCharacter character, Guid attemptId)
    {
        using var response = await AskAsync(character, attemptId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadAsync(response)).Property("outcome").GetString();
    }

    /// <summary>What comes out of these cards when the wait is over.</summary>
    public async Task<string?> OutcomeOfAsync(SignedInCharacter character, Guid[] cardIds)
    {
        var attemptId = await StartedAsync(character, cardIds);
        factory.Clock.Advance(DefaultWait);
        return await OutcomeAsync(character, attemptId);
    }

    /// <summary>Makes the recipe's product and returns its pickup code.</summary>
    public async Task<string> MadeAsync(SignedInCharacter character, Recipe recipe) =>
        await MadeAsync(character, await CardsForAsync(recipe));

    /// <summary>Makes the product of these cards and returns its pickup code.</summary>
    public async Task<string> MadeAsync(SignedInCharacter character, Guid[] cardIds)
    {
        var attemptId = await StartedAsync(character, cardIds);
        factory.Clock.Advance(DefaultWait);
        using var response = await AskAsync(character, attemptId);
        return (await ReadAsync(response)).Property("pickupCode").GetString()!;
    }

    /// <summary>Makes that many products of a one-card recipe, without the requests a player would send.</summary>
    public async Task MakeManyAsync(SignedInCharacter character, Recipe recipe, int count)
    {
        var workbenches = factory.Services.GetRequiredService<IWorkbenchService>();
        var characterId = character.Summary.CharacterId;
        foreach (var card in await CardsAsync(recipe.Ingredient, count))
        {
            var started = await workbenches.StartAsync(characterId, lab.Workbench, Guid.NewGuid(), [card], false, Token);
            factory.Clock.Advance(DefaultWait);
            var made = await workbenches.FinishAsync(
                characterId, lab.Workbench, started.Attempt!.AttemptId, Token);
            Assert.NotNull(made.Attempt!.Result!.Product);
        }
    }

    public async Task<string> AdministratorAsync() =>
        administratorToken ??= await AdministratorAuthenticationFactory.SignInAsync(Client, "local-admin-password-1");

    /// <summary>The administrator account must exist already; signing in a character creates it.</summary>
    public async Task<string> ReaderAsync()
    {
        using var created = await SendAsync(Client, HttpMethod.Post, "/local/api/v1/admin/accounts", await AdministratorAsync(),
            payload: new { userName = "auditor", password = "reader-account-password-1", role = "reader" });
        created.EnsureSuccessStatusCode();
        return await AdministratorAuthenticationFactory.SignInReaderAsync(Client);
    }

    public async Task<SirenDocument> ProductsAsync(string query = "", string? token = null)
    {
        using var response = await SendAsync(
            Client, HttpMethod.Get, $"{ProductsPath}{query}", token ?? await AdministratorAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <summary>The product the character collects with this code.</summary>
    public async Task<Guid> ProductIdAsync(string pickupCode) =>
        Assert.Single((await ProductsAsync($"?pickupCode={pickupCode}")).Entities())
            .GetProperty("properties").GetProperty("productId").GetGuid();

    public async Task<SirenDocument> ProductAsync(Guid productId)
    {
        using var response = await SendAsync(
            Client, HttpMethod.Get, $"{ProductsPath}/{productId:D}", await AdministratorAsync());
        return await ReadAsync(response);
    }

    public async Task<string?> StateAsync(Guid productId) =>
        (await ProductAsync(productId)).Property("state").GetString();

    public async Task<Guid> CopyIdAsync(Guid productId) => (await ProductAsync(productId)).Property("copyId").GetGuid();

    public async Task<HttpResponseMessage> PrintAsync(Guid[] productIds, Guid? printId = null) =>
        await SendAsync(Client, HttpMethod.Post, $"{ProductsPath}/print", await AdministratorAsync(),
            payload: new { printId = printId ?? Guid.NewGuid(), productIds });

    public async Task PrintedAsync(params Guid[] productIds)
    {
        using var response = await PrintAsync(productIds);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task<HttpResponseMessage> HandOverAsync(Guid productId, string? pickupCode, Guid? requestId = null) =>
        await SendAsync(Client, HttpMethod.Post, $"{ProductsPath}/{productId:D}/hand-over", await AdministratorAsync(),
            payload: new { requestId = requestId ?? Guid.NewGuid(), pickupCode });

    public async Task<HttpResponseMessage> CancelAsync(Guid productId, bool sawPrinted = false, Guid? requestId = null,
        string? token = null) =>
        await SendAsync(Client, HttpMethod.Post, $"{ProductsPath}/{productId:D}/cancel", token ?? await AdministratorAsync(),
            payload: new { requestId = requestId ?? Guid.NewGuid(), sawPrinted });

    public async Task<HttpResponseMessage> CloseRequestAsync(Guid requestId, string action) =>
        await SendAsync(Client, HttpMethod.Post, $"{ProductsPath}/closed-requests", await AdministratorAsync(),
            payload: new { requestId, action });

    private async Task<SkillSummary> SkillAsync(string name, GameFlag gameFlag, Guid talentId) =>
        (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
            new SkillDefinition(name, null, 0, true, false, [talentId], [gameFlag], [], [], []), Token)).Value!;
}

/// <summary>The lab the test data works at, with its own flags and settings.</summary>
/// <param name="Role">The role of a substance the lab makes; <see langword="null"/> when it makes items.</param>
internal sealed record TestedLab(
    Workbench Workbench,
    string ScreenPath,
    string Relation,
    SubstanceRole? Role,
    GameFlag AccessFlag,
    GameFlag ImprovementFlag,
    Func<int, WaitTimes> WithWait,
    Func<bool, FailureUsesUpInputs> WithFailureSwitch,
    OpenToEveryone OpenedToEveryone)
{
    public static TestedLab Biochemistry { get; } = new(
        Workbench.BiochemistryLab,
        "/local/api/v1/device/workbenches/biochemistry-lab",
        "urn:scifilarnetwork:rels:biochemistry-lab",
        SubstanceRole.Toxin,
        GameFlag.AccessBiochemistryLab,
        GameFlag.ImprovesBiochemistry,
        seconds => WaitTimes.Default with { BiochemistryLabSeconds = seconds },
        usesUp => FailureUsesUpInputs.Default with { BiochemistryLab = usesUp },
        OpenToEveryone.Default with { BiochemistryLab = true });

    public static TestedLab MedicalChemistry { get; } = new(
        Workbench.MedicalChemistryLab,
        "/local/api/v1/device/workbenches/medical-chemistry-lab",
        "urn:scifilarnetwork:rels:medical-chemistry-lab",
        SubstanceRole.Medicine,
        GameFlag.AccessMedicalChemistryLab,
        GameFlag.ImprovesMedicalChemistry,
        seconds => WaitTimes.Default with { MedicalChemistryLabSeconds = seconds },
        usesUp => FailureUsesUpInputs.Default with { MedicalChemistryLab = usesUp },
        OpenToEveryone.Default with { MedicalChemistryLab = true });

    public static TestedLab Technical { get; } = new(
        Workbench.TechnicalWorkbench,
        "/local/api/v1/device/workbenches/technical-workbench",
        "urn:scifilarnetwork:rels:technical-workbench",
        null,
        GameFlag.AccessTechnicalWorkbench,
        GameFlag.ImprovesItemCreation,
        seconds => WaitTimes.Default with { TechnicalWorkbenchSeconds = seconds },
        usesUp => FailureUsesUpInputs.Default with { TechnicalWorkbench = usesUp },
        OpenToEveryone.Default with { TechnicalWorkbench = true });

    public static IReadOnlyList<TestedLab> All { get; } = [Biochemistry, MedicalChemistry, Technical];

    public static TestedLab Of(Workbench workbench) =>
        All.Single(lab => lab.Workbench == workbench);
}

/// <summary>A product and the one ingredient it is made from.</summary>
internal sealed record Recipe(SubstanceSummary Product, SubstanceSummary Ingredient, int Quantity);

/// <summary>An item and the one component it is made from.</summary>
internal sealed record ItemRecipe(ItemSummary Product, ItemSummary Component, int Quantity);
