using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Management.Api.Substances;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Items;

namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// The substance dialog, for a new substance, an edit, or a clone. A new substance or a clone starts with no type, use
/// mode or efficacy unless cloned, and gets its recipe here when its type's role has one; choosing an ingredient type
/// clears the recipe. A chosen or removed picture is kept until Save, which sends the details first and then the picture
/// change. Numbers and choices are checked here, so a typing mistake sends nothing.
/// </summary>
public sealed class SubstanceEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Func<SubstanceEditorViewModel, Task<bool>> _submit;
    private readonly Func<Task<byte[]?>> _pickImage;
    private readonly int _maximumImageByteCount;
    private readonly SubstanceRecipeLimits _recipeLimits;
    private string _effect = string.Empty;
    private string _costText = "0";
    private string _recipeLevelText = "0";
    private bool _hasSavedRecipe;
    private string _efficacyText = string.Empty;
    private DateTime? _expiresOn;
    private SubstanceChoice? _selectedType;
    private SubstanceChoice? _selectedRarity;
    private SubstanceOption? _selectedUseMode;
    private byte[]? _previewImage;
    private ItemImageChange _imageChange;
    private SubstanceIngredientListItem? _selectedIngredient;
    private Func<string, Task<IReadOnlyList<SubstanceChoice>>>? _searchIngredients;
    private Func<SubstanceIngredientEditorViewModel, Task>? _showIngredientEditor;
    private bool _isCreated;

    internal SubstanceEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        IReadOnlyList<SubstanceChoice> types,
        IReadOnlyList<SubstanceChoice> rarities,
        IReadOnlyList<SubstanceOption> useModes,
        bool isClone,
        SubstanceRecipeLimits recipeLimits,
        int maximumImageByteCount,
        Func<Task<byte[]?>> pickImage,
        Func<SubstanceEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Types = types;
        Rarities = rarities;
        UseModes = useModes;
        IsClone = isClone;
        _recipeLimits = recipeLimits;
        _maximumImageByteCount = maximumImageByteCount;
        _pickImage = pickImage;
        _submit = submit;
        _selectedRarity = rarities.Count > 0 ? rarities[0] : null;
        ChooseImageCommand = new AsyncCommand(ChooseImageAsync, _ => ErrorMessage = Translate("networks.imageReadError"));
        RemoveImageCommand = new DelegateCommand(RemoveImage, () => HasPreviewImage);
        AddIngredientCommand = new AsyncCommand(AddIngredientAsync, _ => ErrorMessage = Translate("common.error"), CanEditRecipe);
        ChangeQuantityCommand = new AsyncCommand(ChangeQuantityAsync, _ => ErrorMessage = Translate("common.error"),
            () => CanEditRecipe() && SelectedIngredient is not null);
        RemoveIngredientCommand = new DelegateCommand(RemoveIngredient, () => CanEditRecipe() && SelectedIngredient is not null);
        Ingredients.CollectionChanged += (_, _) => UpdateRecipeLevel();
    }

    public IReadOnlyList<SubstanceChoice> Types { get; }

    public IReadOnlyList<SubstanceChoice> Rarities { get; }

    public IReadOnlyList<SubstanceOption> UseModes { get; }

    /// <summary>Whether the dialog creates a clone; it then shows a note that the name and the recipe must differ.</summary>
    public bool IsClone { get; }

    public AsyncCommand ChooseImageCommand { get; }

    public DelegateCommand RemoveImageCommand { get; }

    public AsyncCommand AddIngredientCommand { get; }

    public AsyncCommand ChangeQuantityCommand { get; }

    public DelegateCommand RemoveIngredientCommand { get; }

    /// <summary>The recipe a new substance or clone is created with; changed here, sent with the first save.</summary>
    public ObservableCollection<SubstanceIngredientListItem> Ingredients { get; } = [];

    public SubstanceIngredientListItem? SelectedIngredient
    {
        get => _selectedIngredient;
        set
        {
            if (_selectedIngredient == value)
            {
                return;
            }

            _selectedIngredient = value;
            OnPropertyChanged();
            NotifyRecipeCommandsChanged();
        }
    }

    public string RecipeLabel => Translate("substances.recipe");

    public string AddIngredientLabel => Translate("substances.addIngredient");

    public string ChangeQuantityLabel => Translate("substances.changeQuantity");

    public string RemoveIngredientLabel => Translate("substances.removeIngredient");

    public string TypeLabel => Translate("substances.type");

    public string RarityLabel => Translate("substances.rarity");

    public string UseModeLabel => Translate("substances.useMode");

    public string EfficacyLabel => Translate("substances.efficacy");

    public string EffectLabel => Translate("substances.effect");

    public string CostLabel => Translate("substances.cost");

    public string ExpiresOnLabel => Translate("substances.expiresOn");

    public string DescriptionHelp => Translate("substances.descriptionHelp");

    public string ImageLabel => Translate("substances.image");

    public string ImageHelp => Translate("substances.imageHelp");

    public string ChooseImageLabel => Translate("networks.chooseImage");

    public string RemoveImageLabel => Translate("networks.removeImage");

    public string CloneNote => Translate("substances.cloneNote");

    public string Effect
    {
        get => _effect;
        set => Set(ref _effect, value);
    }

    public string CostText
    {
        get => _costText;
        set => Set(ref _costText, value);
    }

    public string EfficacyText
    {
        get => _efficacyText;
        set => Set(ref _efficacyText, value);
    }

    public string RecipeLevelLabel => Translate("substances.recipeLevel");

    /// <summary>The level a character needs at the workbench to make the substance.</summary>
    public string RecipeLevelText
    {
        get => _recipeLevelText;
        set => Set(ref _recipeLevelText, value);
    }

    /// <summary>Whether the dialog shows the recipe level: only for a substance with a recipe.</summary>
    public bool HasRecipeLevel => EditsRecipe ? Ingredients.Count > 0 : _hasSavedRecipe;

    public DateTime? ExpiresOn
    {
        get => _expiresOn;
        set
        {
            if (_expiresOn == value)
            {
                return;
            }

            _expiresOn = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The type; choosing an ingredient type in a new substance or clone clears its recipe.</summary>
    public SubstanceChoice? SelectedType
    {
        get => _selectedType;
        set
        {
            if (_selectedType == value)
            {
                return;
            }

            _selectedType = value;
            OnPropertyChanged();
            if (!TypeHasRecipe)
            {
                Ingredients.Clear();
            }

            OnPropertyChanged(nameof(EditsRecipe));
            OnPropertyChanged(nameof(HasRecipeLevel));
            NotifyRecipeCommandsChanged();
        }
    }

    public SubstanceChoice? SelectedRarity
    {
        get => _selectedRarity;
        set
        {
            if (_selectedRarity == value)
            {
                return;
            }

            _selectedRarity = value;
            OnPropertyChanged();
        }
    }

    public SubstanceOption? SelectedUseMode
    {
        get => _selectedUseMode;
        set
        {
            if (_selectedUseMode == value)
            {
                return;
            }

            _selectedUseMode = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The picture shown in the dialog: the chosen file, else the saved picture, else none.</summary>
    public byte[]? PreviewImage
    {
        get => _previewImage;
        private set
        {
            _previewImage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPreviewImage));
            RemoveImageCommand.NotifyCanExecuteChanged();
        }
    }

    public bool HasPreviewImage => PreviewImage is not null;

    /// <summary>Whether the dialog shows the recipe: a new substance or clone whose type has a recipe.</summary>
    public bool EditsRecipe => _showIngredientEditor is not null && TypeHasRecipe;

    internal ItemImageChange ImageChange => _imageChange;

    private bool TypeHasRecipe => SelectedType is { Role: { } role } && role != SubstanceProperties.IngredientRole;

    internal void Apply(SubstanceProperties substance)
    {
        Name = substance.Name;
        Description = substance.Description ?? string.Empty;
        Effect = substance.Effect ?? string.Empty;
        CostText = substance.Cost.ToString(CultureInfo.CurrentCulture);
        EfficacyText = substance.Efficacy.ToString(CultureInfo.CurrentCulture);
        RecipeLevelText = substance.RecipeLevel.ToString(CultureInfo.CurrentCulture);
        _hasSavedRecipe = substance.Ingredients.Count > 0;
        OnPropertyChanged(nameof(HasRecipeLevel));
        ExpiresOn = substance.ExpiresOn is { } date ? date.ToDateTime(TimeOnly.MinValue) : null;
        SelectedType = Types.FirstOrDefault(type => type.Id == substance.SubstanceTypeId);
        SelectedRarity = Rarities.FirstOrDefault(rarity => rarity.Id == substance.RarityId);
        SelectedUseMode = UseModes.FirstOrDefault(useMode => useMode.Value == substance.UseMode) ?? SelectedUseMode;
    }

    internal void ShowSavedImage(byte[]? image)
    {
        if (_imageChange == ItemImageChange.None)
        {
            PreviewImage = image;
        }
    }

    internal void MarkImageChangeSaved() => _imageChange = ItemImageChange.None;

    /// <summary>
    /// Lets the dialog set the recipe a new substance or clone starts with; a clone's recipe must change, because two
    /// substances cannot have the same recipe.
    /// </summary>
    internal void EditRecipe(
        IEnumerable<SubstanceIngredientProperties> ingredients,
        Func<string, Task<IReadOnlyList<SubstanceChoice>>> search,
        Func<SubstanceIngredientEditorViewModel, Task> showIngredientEditor)
    {
        _searchIngredients = search;
        _showIngredientEditor = showIngredientEditor;
        foreach (var ingredient in ingredients)
        {
            Ingredients.Add(ToIngredientItem(ingredient.SubstanceId, ingredient.Name, ingredient.Quantity, ingredient.IsArchived));
        }

        OnPropertyChanged(nameof(EditsRecipe));
        NotifyRecipeCommandsChanged();
    }

    /// <summary>After the substance is created, later saves change only its details, so the recipe is fixed.</summary>
    internal void MarkCreated()
    {
        _isCreated = true;
        NotifyRecipeCommandsChanged();
    }

    internal IReadOnlyList<SubstanceIngredientProperties> IngredientsToSave() =>
        [.. Ingredients.Select(ingredient => new SubstanceIngredientProperties(ingredient.SubstanceId, ingredient.Name, ingredient.Quantity, false))];

    /// <summary>Checks the choices and typed numbers; shows the error and returns <see langword="false"/> when one is not valid.</summary>
    internal bool ValidateInput()
    {
        string? error =
            SelectedType is null ? "errors.unknownSubstanceType"
            : SelectedRarity is null ? "errors.unknownRarity"
            : SelectedUseMode is null ? "errors.invalidUseMode"
            : !int.TryParse(CostText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out _) ? "errors.invalidSubstanceCost"
            : !int.TryParse(EfficacyText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out _) ? "errors.invalidEfficacy"
            : HasRecipeLevel && !int.TryParse(RecipeLevelText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out _)
                ? "errors.invalidRecipeLevel"
            : null;
        if (error is null)
        {
            return true;
        }

        ErrorMessage = Localizer.TranslateApiError(error, Locale);
        return false;
    }

    /// <summary>The details to save; <paramref name="version"/> is set for an edit.</summary>
    /// <param name="ingredients">The recipe a new substance or clone starts with.</param>
    internal JsonElement CreateBody(long? version, IReadOnlyList<SubstanceIngredientProperties>? ingredients,
        Guid? clonedFromSubstanceId) =>
        JsonSerializer.SerializeToElement(
            new
            {
                version,
                name = Name,
                substanceTypeId = SelectedType?.Id ?? Guid.Empty,
                rarityId = SelectedRarity?.Id ?? Guid.Empty,
                description = Blank(Description),
                effect = Blank(Effect),
                cost = int.Parse(CostText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture),
                expiresOn = ExpiresOn is { } date ? DateOnly.FromDateTime(date) : (DateOnly?)null,
                useMode = SelectedUseMode?.Value,
                efficacy = int.Parse(EfficacyText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture),
                recipeLevel = HasRecipeLevel ? int.Parse(RecipeLevelText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture) : 0,
                ingredients = ingredients?.Select(ingredient => new { substanceId = ingredient.SubstanceId, quantity = ingredient.Quantity })
                    .ToArray(),
                clonedFromSubstanceId
            },
            JsonOptions);

    internal JsonElement CreateImageBody(long version) =>
        JsonSerializer.SerializeToElement(
            _imageChange == ItemImageChange.Upload ? new { version, content = PreviewImage } : (object)new { version },
            JsonOptions);

    private protected override Task<bool> SubmitAsync() => ValidateInput() ? _submit(this) : Task.FromResult(false);

    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private bool CanEditRecipe() => EditsRecipe && !_isCreated;

    private async Task ChooseImageAsync()
    {
        if (await _pickImage() is not { } image)
        {
            return;
        }

        if (image.Length > _maximumImageByteCount)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.imageTooLarge", Locale);
            return;
        }

        ErrorMessage = null;
        _imageChange = ItemImageChange.Upload;
        PreviewImage = image;
    }

    private void RemoveImage()
    {
        _imageChange = ItemImageChange.Remove;
        PreviewImage = null;
    }

    private async Task AddIngredientAsync()
    {
        var editor = new SubstanceIngredientEditorViewModel(Localizer, Locale, "substances.addIngredient", null, 1, _searchIngredients,
            editor =>
            {
                var error =
                    Ingredients.Any(ingredient => ingredient.SubstanceId == editor.SelectedIngredient!.Id) ? "errors.ingredientAlreadyAdded"
                    : Ingredients.Count >= _recipeLimits.MaximumIngredients ? "errors.tooManyIngredients"
                    : QuantityError(editor);
                if (error is not null)
                {
                    editor.ErrorMessage = Localizer.TranslateApiError(error, Locale);
                    return Task.FromResult(false);
                }

                Ingredients.Add(ToIngredientItem(editor.SelectedIngredient!.Id!.Value, editor.SelectedIngredient.Name, editor.Quantity, false));
                return Task.FromResult(true);
            });
        await editor.SearchCommand.ExecuteAsync();
        await _showIngredientEditor!(editor);
    }

    private async Task ChangeQuantityAsync()
    {
        var ingredient = SelectedIngredient!;
        var editor = new SubstanceIngredientEditorViewModel(Localizer, Locale, "substances.changeQuantity", ingredient.Name,
            ingredient.Quantity, null,
            editor =>
            {
                if (QuantityError(editor) is { } error)
                {
                    editor.ErrorMessage = Localizer.TranslateApiError(error, Locale);
                    return Task.FromResult(false);
                }

                Ingredients[Ingredients.IndexOf(ingredient)] =
                    ToIngredientItem(ingredient.SubstanceId, ingredient.Name, editor.Quantity, ingredient.IsArchived);
                return Task.FromResult(true);
            });
        await _showIngredientEditor!(editor);
    }

    private string? QuantityError(SubstanceIngredientEditorViewModel editor) =>
        editor.Quantity < 1 || editor.Quantity > _recipeLimits.MaximumQuantity ? "errors.invalidQuantity" : null;

    /// <summary>Removes without asking, unlike a saved recipe, because nothing is saved until the substance is.</summary>
    private void RemoveIngredient() => Ingredients.Remove(SelectedIngredient!);

    /// <summary>An archived ingredient is marked, because the server refuses to create a substance with it.</summary>
    private SubstanceIngredientListItem ToIngredientItem(Guid substanceId, string name, int quantity, bool isArchived) =>
        new(substanceId, name, quantity, isArchived,
            isArchived ? $"{quantity} × {name} {Translate("substances.archivedIngredientTag")}" : $"{quantity} × {name}");

    /// <summary>An emptied recipe has no level, so one added later starts again from 0.</summary>
    private void UpdateRecipeLevel()
    {
        if (Ingredients.Count == 0)
        {
            RecipeLevelText = "0";
        }

        OnPropertyChanged(nameof(HasRecipeLevel));
    }

    private void NotifyRecipeCommandsChanged()
    {
        AddIngredientCommand.NotifyCanExecuteChanged();
        ChangeQuantityCommand.NotifyCanExecuteChanged();
        RemoveIngredientCommand.NotifyCanExecuteChanged();
    }

    private void Set(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }
}
