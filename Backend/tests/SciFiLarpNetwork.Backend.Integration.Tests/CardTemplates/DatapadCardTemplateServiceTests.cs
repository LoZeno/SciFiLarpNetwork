using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class DatapadCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<DatapadCardDocument>(factory)
{
    protected override ICardTemplateService<DatapadCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<DatapadCardDocument>>(CardTemplateKeys.Datapad);

    protected override DatapadCardDocument Sample { get; } = new("en", new Dictionary<string, string>(),
        [new DatapadCard("Captain's log", "ABC123", "A battered datapad.", IDatapadPrintService.SampleQrCode, false)]);

    protected override Guid StreamId => CardTemplateDocument.DatapadStreamId;

    protected override string CardKind => "datapad";

    protected override string DefaultTemplateStart => "// Default datapad card template.";
}
