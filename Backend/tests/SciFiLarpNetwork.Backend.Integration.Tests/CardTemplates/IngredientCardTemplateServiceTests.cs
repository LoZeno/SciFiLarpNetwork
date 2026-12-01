using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class IngredientCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<SubstanceCardDocument>(factory)
{
    protected override ICardTemplateService<SubstanceCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<SubstanceCardDocument>>(CardTemplateKeys.Ingredient);

    protected override SubstanceCardDocument Sample { get; } = new(SubstanceCardKind.Ingredient, "en",
        new Dictionary<string, string>(), new Dictionary<SubstanceUseMode, string>(), SampleIngredientCards.Cards);

    protected override Guid StreamId => CardTemplateDocument.IngredientStreamId;

    protected override string CardKind => "ingredient";

    protected override string DefaultTemplateStart => "// Default ingredient card template.";
}
