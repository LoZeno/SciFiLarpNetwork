using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>Keeps the Typst template that prints item cards.</summary>
public interface IItemCardTemplateService : ICardTemplateService<ItemCardDocument>;
