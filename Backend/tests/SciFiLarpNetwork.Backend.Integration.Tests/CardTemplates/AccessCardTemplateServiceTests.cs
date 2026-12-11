using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class AccessCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<AccessCardDocument>(factory)
{
    protected override ICardTemplateService<AccessCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<AccessCardDocument>>(CardTemplateKeys.Access);

    protected override AccessCardDocument Sample { get; } = new("en", new Dictionary<string, string>(),
        [SampleAccessCards.Cards[0]]);

    protected override Guid StreamId => CardTemplateDocument.AccessStreamId;

    protected override string CardKind => "access";

    protected override string DefaultTemplateStart => "// Default network access card template.";
}
