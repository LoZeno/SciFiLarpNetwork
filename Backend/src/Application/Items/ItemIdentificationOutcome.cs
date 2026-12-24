namespace SciFiLarpNetwork.Backend.Application.Items;

public enum ItemIdentificationOutcome
{
    Succeeded,

    /// <summary>No card has the code, or the text is not a QR code of a card.</summary>
    CodeNotRecognized,

    /// <summary>The card is of something else, such as a substance, a datapad or a character.</summary>
    NotAnItem
}
