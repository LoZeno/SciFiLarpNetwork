using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("CardTemplates database")]
public sealed class PlugCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<PlugCardDocument>(factory)
{
    protected override ICardTemplateService<PlugCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<PlugCardDocument>>(CardTemplateKeys.Plug);

    protected override PlugCardDocument Sample { get; } = new(HackingPlugTestData.CardTexts, [SamplePlugCards.Cards[0]]);

    protected override Guid StreamId => CardTemplateDocument.PlugStreamId;

    protected override string CardKind => "plug";

    protected override string DefaultTemplateStart => "// Default hacking plug card template.";
}
