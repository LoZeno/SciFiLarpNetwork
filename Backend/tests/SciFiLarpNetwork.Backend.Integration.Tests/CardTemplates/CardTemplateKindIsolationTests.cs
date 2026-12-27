using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

/// <summary>Each card kind keeps its own template, so changing one never changes another.</summary>
[Collection("CardTemplates database")]
public sealed class CardTemplateKindIsolationTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Character = CardTemplateKeys.Character;
    private const string Item = CardTemplateKeys.Item;
    private const string Ingredient = CardTemplateKeys.Ingredient;
    private const string Substance = CardTemplateKeys.Substance;
    private const string Datapad = CardTemplateKeys.Datapad;
    private const string Access = CardTemplateKeys.Access;
    private const string Plug = CardTemplateKeys.Plug;

    private static readonly string[] AllKinds = [Character, Item, Ingredient, Substance, Datapad, Access, Plug];

    private static readonly CharacterCardDocument CharacterSample =
        new("en", new Dictionary<string, string>(), SampleCharacterCards.Cards);

    private static readonly ItemCardDocument ItemSample = new("en", new Dictionary<string, string>(), SampleItemCards.Cards);

    private static readonly SubstanceCardDocument IngredientSample = new(SubstanceCardKind.Ingredient, "en",
        new Dictionary<string, string>(), new Dictionary<SubstanceRole, string>(), new Dictionary<SubstanceUseMode, string>(),
        SampleIngredientCards.Cards);

    private static readonly SubstanceCardDocument SubstanceSample = new(SubstanceCardKind.Substance, "en",
        new Dictionary<string, string>(), new Dictionary<SubstanceRole, string>(), new Dictionary<SubstanceUseMode, string>(),
        SampleSubstanceCards.Cards);

    private static readonly DatapadCardDocument DatapadSample = new("en", new Dictionary<string, string>(), SampleDatapadCards.Cards);

    private static readonly AccessCardDocument AccessSample = new("en", new Dictionary<string, string>(), SampleAccessCards.Cards);

    private static readonly PlugCardDocument PlugSample = new(HackingPlugTestData.CardTexts, SamplePlugCards.Cards);

    public static TheoryData<string> Kinds => [.. AllKinds];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadChangesOnlyItsOwnKind(string kind)
    {
        await UploadAsync(kind);

        Assert.Equal(AllKinds.ToDictionary(other => other, other => other != kind), await KindsUseDefaultAsync());
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ResetKeepsTheOtherKindsUploads(string kind)
    {
        foreach (var each in AllKinds)
        {
            await UploadAsync(each);
        }

        await Templates(kind).ResetAsync(1, Token);

        Assert.Equal(AllKinds.ToDictionary(other => other, other => other == kind), await KindsUseDefaultAsync());
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task EachKindKeepsItsOwnUpload()
    {
        foreach (var kind in AllKinds)
        {
            await UploadAsync(kind);
        }

        List<byte[]> sources = [];
        foreach (var kind in AllKinds)
        {
            sources.Add(await Templates(kind).GetSourceAsync(Token));
        }

        Assert.Equal(AllKinds.Select(TemplateOf), sources);
    }

    private static byte[] TemplateOf(string kind) =>
        Encoding.UTF8.GetBytes($"#let data = json(\"cards.json\")\n{kind} template");

    private Task<CardTemplateResult> UploadAsync(string kind) =>
        kind switch
        {
            Character => Service<CharacterCardDocument>(kind).UploadAsync(0, TemplateOf(kind), CharacterSample, Token),
            Item => Service<ItemCardDocument>(kind).UploadAsync(0, TemplateOf(kind), ItemSample, Token),
            Ingredient => Service<SubstanceCardDocument>(kind).UploadAsync(0, TemplateOf(kind), IngredientSample, Token),
            Datapad => Service<DatapadCardDocument>(kind).UploadAsync(0, TemplateOf(kind), DatapadSample, Token),
            Access => Service<AccessCardDocument>(kind).UploadAsync(0, TemplateOf(kind), AccessSample, Token),
            Plug => Service<PlugCardDocument>(kind).UploadAsync(0, TemplateOf(kind), PlugSample, Token),
            _ => Service<SubstanceCardDocument>(kind).UploadAsync(0, TemplateOf(kind), SubstanceSample, Token)
        };

    /// <summary>The kind's template service, seen through the members that do not depend on the card data.</summary>
    private KindTemplates Templates(string kind) =>
        kind switch
        {
            Character => KindTemplates.Of(Service<CharacterCardDocument>(kind)),
            Item => KindTemplates.Of(Service<ItemCardDocument>(kind)),
            Datapad => KindTemplates.Of(Service<DatapadCardDocument>(kind)),
            Access => KindTemplates.Of(Service<AccessCardDocument>(kind)),
            Plug => KindTemplates.Of(Service<PlugCardDocument>(kind)),
            _ => KindTemplates.Of(Service<SubstanceCardDocument>(kind))
        };

    private ICardTemplateService<TDocument> Service<TDocument>(string kind) =>
        factory.Services.GetRequiredKeyedService<ICardTemplateService<TDocument>>(kind);

    /// <summary>
    /// Every kind's state at once, so a change that silently did nothing cannot pass: the changed kind must show the
    /// change and the other kinds must not.
    /// </summary>
    private async Task<Dictionary<string, bool>> KindsUseDefaultAsync()
    {
        var states = new Dictionary<string, bool>();
        foreach (var kind in AllKinds)
        {
            states[kind] = (await Templates(kind).GetTemplateAsync(Token)).IsDefault;
        }

        return states;
    }

    private sealed record KindTemplates(
        Func<CancellationToken, Task<CardTemplateSummary>> GetTemplateAsync,
        Func<CancellationToken, Task<byte[]>> GetSourceAsync,
        Func<long, CancellationToken, Task<CardTemplateResult>> ResetAsync)
    {
        public static KindTemplates Of<TDocument>(ICardTemplateService<TDocument> templates) =>
            new(token => templates.GetTemplateAsync(token), token => templates.GetSourceAsync(token),
                (version, token) => templates.ResetAsync(version, token));
    }
}
