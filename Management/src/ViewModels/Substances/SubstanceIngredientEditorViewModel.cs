using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// The recipe dialog: to add an ingredient it offers the ingredients found by a search and a quantity; to change a
/// quantity it offers only the quantity.
/// </summary>
public sealed class SubstanceIngredientEditorViewModel : CatalogEditorViewModel
{
    private readonly Func<string, Task<IReadOnlyList<SubstanceChoice>>>? _search;
    private readonly Func<SubstanceIngredientEditorViewModel, Task<bool>> _submit;
    private string _quantityText;
    private string _searchText = string.Empty;
    private SubstanceChoice? _selectedIngredient;

    internal SubstanceIngredientEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        string? ingredientName,
        int quantity,
        Func<string, Task<IReadOnlyList<SubstanceChoice>>>? search,
        Func<SubstanceIngredientEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        IngredientName = ingredientName;
        _quantityText = quantity.ToString(CultureInfo.CurrentCulture);
        _search = search;
        _submit = submit;
        SearchCommand = new AsyncCommand(SearchCoreAsync, _ => ErrorMessage = Translate("common.error"), () => _search is not null);
    }

    /// <summary>The ingredient whose quantity changes, or <see langword="null"/> when one is being added.</summary>
    public string? IngredientName { get; }

    public bool IsAdding => IngredientName is null;

    public AsyncCommand SearchCommand { get; }

    public ObservableCollection<SubstanceChoice> Choices { get; } = [];

    public string IngredientLabel => Translate("substances.ingredient");

    public string QuantityLabel => Translate("substances.quantity");

    public string SearchLabel => Translate("substances.search");

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            if (_quantityText == value)
            {
                return;
            }

            _quantityText = value;
            OnPropertyChanged();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            OnPropertyChanged();
        }
    }

    public SubstanceChoice? SelectedIngredient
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
        }
    }

    internal int Quantity => int.Parse(QuantityText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture);

    internal JsonElement CreateAddBody(long version) =>
        JsonSerializer.SerializeToElement(new { version, substanceId = SelectedIngredient?.Id ?? Guid.Empty, quantity = Quantity });

    internal JsonElement CreateQuantityBody(long version) => JsonSerializer.SerializeToElement(new { version, quantity = Quantity });

    private protected override Task<bool> SubmitAsync()
    {
        if (!int.TryParse(QuantityText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out _))
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidQuantity", Locale);
            return Task.FromResult(false);
        }

        if (IsAdding && SelectedIngredient is null)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.unknownIngredient", Locale);
            return Task.FromResult(false);
        }

        return _submit(this);
    }

    private async Task SearchCoreAsync()
    {
        var found = await _search!(SearchText);
        Choices.Clear();
        foreach (var choice in found)
        {
            Choices.Add(choice);
        }

        SelectedIngredient = Choices.FirstOrDefault();
    }
}
