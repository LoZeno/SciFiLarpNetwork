using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>Keeps the Typst template that prints character cards.</summary>
public interface ICharacterCardTemplateService : ICardTemplateService<CharacterCardDocument>;
