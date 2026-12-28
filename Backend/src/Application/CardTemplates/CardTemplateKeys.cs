namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// The service keys of the <see cref="ICardTemplateService{TDocument}"/> of each card kind; each key is also the kind's
/// name in the template events and the API path.
/// </summary>
public static class CardTemplateKeys
{
    /// <summary>The character-card template, an <c>ICardTemplateService&lt;CharacterCardDocument&gt;</c>.</summary>
    public const string Character = "character";

    /// <summary>The item-card template, an <c>ICardTemplateService&lt;ItemCardDocument&gt;</c>.</summary>
    public const string Item = "item";

    /// <summary>
    /// The ingredient-card template, an <c>ICardTemplateService&lt;SubstanceCardDocument&gt;</c>: ingredient and substance
    /// cards share <c>SubstanceCardDocument</c>, and its <c>Kind</c> picks the card shape.
    /// </summary>
    public const string Ingredient = "ingredient";

    /// <summary>The substance-card template, an <c>ICardTemplateService&lt;SubstanceCardDocument&gt;</c>.</summary>
    public const string Substance = "substance";

    /// <summary>The datapad-card template, an <c>ICardTemplateService&lt;DatapadCardDocument&gt;</c>.</summary>
    public const string Datapad = "datapad";

    /// <summary>The network access-card template, an <c>ICardTemplateService&lt;AccessCardDocument&gt;</c>.</summary>
    public const string Access = "access";

    /// <summary>The hacking plug-card template, an <c>ICardTemplateService&lt;PlugCardDocument&gt;</c>.</summary>
    public const string Plug = "plug";
}
