using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("CardTemplates database")]
public sealed class IngredientCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<SubstanceCardDocument>(factory)
{
    protected override ICardTemplateService<SubstanceCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<SubstanceCardDocument>>(CardTemplateKeys.Ingredient);

    protected override SubstanceCardDocument Sample { get; } = new(SubstanceCardKind.Ingredient, "en",
        new Dictionary<string, string>(), new Dictionary<SubstanceRole, string>(), new Dictionary<SubstanceUseMode, string>(),
        SampleIngredientCards.Cards);

    protected override Guid StreamId => CardTemplateDocument.IngredientStreamId;

    protected override string CardKind => "ingredient";

    protected override string DefaultTemplateStart => "// Default substance card template,";

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("card.effect != none")]
    [InlineData("card.efficacy == 999")]
    public async Task TemplateThatFailsOnAFieldIngredientsCanHaveIsRejected(string condition)
    {
        var template = Encoding.UTF8.GetBytes(
            $$"""#for card in json("cards.json").cards { if {{condition}} { panic("not handled") } }""");

        var result = await Templates.UploadAsync(0, template, Sample, TestContext.Current.CancellationToken);

        Assert.Equal(CardTemplateOutcome.InvalidTemplate, result.Outcome);
    }
}
