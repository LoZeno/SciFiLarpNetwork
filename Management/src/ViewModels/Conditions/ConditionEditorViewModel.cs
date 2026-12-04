using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>The dialog that creates a condition or changes its name and description.</summary>
public sealed class ConditionEditorViewModel(
    IManagementLocalizer localizer,
    string locale,
    string titleKey,
    Func<ConditionEditorViewModel, Task<bool>> submit)
    : CatalogEditorViewModel(localizer, locale, titleKey)
{
    internal JsonElement CreateRequestBody(long? version) =>
        version is { } current
            ? JsonSerializer.SerializeToElement(new { version = current, name = Name, description = Description })
            : JsonSerializer.SerializeToElement(new { name = Name, description = Description });

    private protected override Task<bool> SubmitAsync() => submit(this);
}
