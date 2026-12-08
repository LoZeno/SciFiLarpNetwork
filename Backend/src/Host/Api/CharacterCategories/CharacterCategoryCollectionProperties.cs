using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

public sealed record CharacterCategoryCollectionProperties(
    CharacterCategoryList List,
    string Title,
    string Description,
    bool IncludesArchived);
