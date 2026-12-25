using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("CardTemplates database")]
public sealed class SubstanceCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<SubstanceCardDocument>(factory)
{
    protected override ICardTemplateService<SubstanceCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<SubstanceCardDocument>>(CardTemplateKeys.Substance);

    protected override SubstanceCardDocument Sample { get; } = new(SubstanceCardKind.Substance, "en",
        new Dictionary<string, string>(), new Dictionary<SubstanceRole, string>(), new Dictionary<SubstanceUseMode, string>(),
        SampleSubstanceCards.Cards);

    protected override Guid StreamId => CardTemplateDocument.SubstanceStreamId;

    protected override string CardKind => "substance";

    protected override string DefaultTemplateStart => "// Default substance card template,";
}
