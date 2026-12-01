using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class ItemCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<ItemCardDocument>(factory)
{
    protected override ICardTemplateService<ItemCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<ItemCardDocument>>(CardTemplateKeys.Item);

    protected override ItemCardDocument Sample { get; } =
        new("en", new Dictionary<string, string>(), SampleItemCards.Cards);

    protected override Guid StreamId => CardTemplateDocument.ItemStreamId;

    protected override string CardKind => "item";

    protected override string DefaultTemplateStart => "// Default item card template.";
}
