namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>The screen operations a species or character-type list runs for its commands.</summary>
internal interface ICharacterCategoryListHost
{
    bool CanWrite { get; }

    bool CanChange { get; }

    string Translate(string key);

    Task CreateAsync(CharacterCategoryListViewModel list);

    Task EditAsync(CharacterCategoryListViewModel list);

    Task ToggleArchiveAsync(CharacterCategoryListViewModel list);

    Task ReloadAsync(CharacterCategoryListViewModel list);

    void HandleUnexpectedFailure(Exception exception);
}
