namespace SciFiLarpNetwork.Backend.Application.Substances;

public enum SubstanceIdentificationOutcome
{
    Succeeded,

    /// <summary>No card has the code, or the text is not a QR code of a card.</summary>
    CodeNotRecognized,

    /// <summary>The card is of something else, such as an item, a datapad or a character.</summary>
    NotASubstance,

    /// <summary>The card is of a substance whose role the character cannot read; nothing more may be told.</summary>
    NotIdentifiable
}
