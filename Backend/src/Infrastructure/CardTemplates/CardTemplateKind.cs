using SciFiLarpNetwork.Backend.Application.CardTemplates;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;

/// <param name="Name">The card kind recorded in the template events, for example <c>character</c>.</param>
/// <param name="StreamId">The well-known id of the kind's template stream.</param>
/// <param name="DefaultResourceName">The embedded resource holding the kind's default template.</param>
internal sealed record CardTemplateKind(string Name, Guid StreamId, string DefaultResourceName)
{
    public static readonly CardTemplateKind Character = new(CardTemplateKeys.Character,
        CardTemplateDocuments.CardTemplateDocument.CharacterStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.CharacterCards.character-cards.typ");

    public static readonly CardTemplateKind Item = new(CardTemplateKeys.Item,
        CardTemplateDocuments.CardTemplateDocument.ItemStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.Items.ItemCards.item-cards.typ");

    public static readonly CardTemplateKind Ingredient = new(CardTemplateKeys.Ingredient,
        CardTemplateDocuments.CardTemplateDocument.IngredientStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards.substance-cards.typ");

    public static readonly CardTemplateKind Substance = new(CardTemplateKeys.Substance,
        CardTemplateDocuments.CardTemplateDocument.SubstanceStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards.substance-cards.typ");

    public static readonly CardTemplateKind Datapad = new(CardTemplateKeys.Datapad,
        CardTemplateDocuments.CardTemplateDocument.DatapadStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadCards.datapad-cards.typ");

    public static readonly CardTemplateKind Access = new(CardTemplateKeys.Access,
        CardTemplateDocuments.CardTemplateDocument.AccessStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardTemplate.access-cards.typ");

    public static readonly CardTemplateKind Plug = new(CardTemplateKeys.Plug,
        CardTemplateDocuments.CardTemplateDocument.PlugStreamId,
        "SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards.plug-cards.typ");

    public async Task<byte[]> LoadDefaultAsync(CancellationToken cancellationToken)
    {
        await using var resource = typeof(CardTemplateKind).Assembly.GetManifestResourceStream(DefaultResourceName)
            ?? throw new InvalidOperationException($"The embedded resource '{DefaultResourceName}' is missing.");
        using var content = new MemoryStream();
        await resource.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }
}
