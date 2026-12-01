using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class CharacterCardTemplateServiceTests(AdministratorAuthenticationFactory factory)
    : CardTemplateServiceTestsBase<CharacterCardDocument>(factory)
{
    protected override ICardTemplateService<CharacterCardDocument> Templates =>
        Factory.Services.GetRequiredKeyedService<ICardTemplateService<CharacterCardDocument>>(CardTemplateKeys.Character);

    protected override CharacterCardDocument Sample { get; } =
        new("en", new Dictionary<string, string>(), SampleCharacterCards.Cards);

    protected override Guid StreamId => CardTemplateDocument.CharacterStreamId;

    protected override string CardKind => "character";

    protected override string DefaultTemplateStart => "// Default character card template.";
}
