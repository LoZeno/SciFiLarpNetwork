namespace SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;

/// <summary>The state of one card kind's template stream.</summary>
/// <param name="ContentId">The uploaded template in use, or <see langword="null"/> for the default template.</param>
/// <param name="UploadedBy">The actor that uploaded the template in use: the event's user name metadata.</param>
public sealed record CardTemplateDocument(
    Guid Id,
    Guid? ContentId,
    string? UploadedBy,
    DateTimeOffset? UploadedAtUtc)
{
    /// <summary>The well-known id of the character-card template stream.</summary>
    public static readonly Guid CharacterStreamId = new("3d0f6a52-8c1e-4b7d-9a35-c2e4f1b08d67");

    /// <summary>The well-known id of the item-card template stream.</summary>
    public static readonly Guid ItemStreamId = new("b7e41c95-2f6d-4a83-8e1b-5d09c3a7f264");

    /// <summary>The well-known id of the ingredient-card template stream.</summary>
    public static readonly Guid IngredientStreamId = new("5c8e2a17-9d4b-4f63-b0a1-e7f3d6c29b58");

    /// <summary>The well-known id of the substance-card template stream.</summary>
    public static readonly Guid SubstanceStreamId = new("e2a9b4d6-1f7c-4e85-a3b0-8c6d5f1e7a92");

    /// <summary>The well-known id of the datapad-card template stream.</summary>
    public static readonly Guid DatapadStreamId = new("c8a08641-48da-4774-9dab-a7dc78f0ac76");

    /// <summary>The well-known id of the access-card template stream.</summary>
    public static readonly Guid AccessStreamId = new("67e07d84-1f2b-47b0-b8d3-94899a38b2a1");

    /// <summary>The well-known id of the hacking plug-card template stream.</summary>
    public static readonly Guid PlugStreamId = new("1f6b3c0e-5d29-4a7f-8e64-b90d2c7a5e13");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
