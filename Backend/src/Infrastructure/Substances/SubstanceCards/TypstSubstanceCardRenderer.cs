using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <summary>Renders ingredient cards and substance cards with the default templates embedded in this assembly.</summary>
internal sealed class TypstSubstanceCardRenderer(TypstRenderer typst) : ISubstanceCardRenderer
{
    private const string ResourcePrefix = "SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards.";

    private static readonly Lazy<byte[]> IngredientTemplate = new(() => ReadTemplate("ingredient-cards.typ"));

    private static readonly Lazy<byte[]> SubstanceTemplate = new(() => ReadTemplate("substance-cards.typ"));

    public Task<byte[]> RenderAsync(SubstanceCardDocument document, CancellationToken cancellationToken = default) =>
        document.Kind == SubstanceCardKind.Ingredient
            ? typst.RenderAsync(
                new TemplateSubstanceDocument<TemplateIngredientCard>(
                    document.Language,
                    document.Labels,
                    [.. document.Cards.Select(card => TemplateIngredientCard.From(card, UseMode(document, card), QrSvg(card)))]),
                IngredientTemplate.Value,
                cancellationToken)
            : typst.RenderAsync(
                new TemplateSubstanceDocument<TemplateSubstanceCard>(
                    document.Language,
                    document.Labels,
                    [.. document.Cards.Select(card => TemplateSubstanceCard.From(card, UseMode(document, card), QrSvg(card)))]),
                SubstanceTemplate.Value,
                cancellationToken);

    private static string UseMode(SubstanceCardDocument document, SubstanceCard card) =>
        document.UseModes.GetValueOrDefault(card.UseMode, card.UseMode.ToString());

    private static string QrSvg(SubstanceCard card) => TypstRenderer.QrSvg(card.QrCode);

    private static byte[] ReadTemplate(string fileName)
    {
        var resourceName = ResourcePrefix + fileName;
        using var resource = typeof(TypstSubstanceCardRenderer).Assembly.GetManifestResourceStream(resourceName)
                             ?? throw new InvalidOperationException($"The embedded resource '{resourceName}' is missing.");
        using var content = new MemoryStream();
        resource.CopyTo(content);
        return content.ToArray();
    }
}
