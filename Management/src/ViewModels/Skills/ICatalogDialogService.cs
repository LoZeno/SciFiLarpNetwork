using SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <summary>
/// Shows the talent, skill, species, and character-type dialogs. Each editor task completes when its dialog closes.
/// </summary>
public interface ICatalogDialogService
{
    Task ShowTalentEditorAsync(TalentEditorViewModel editor);

    Task ShowSkillEditorAsync(SkillEditorViewModel editor);

    Task ShowCharacterCategoryEditorAsync(CharacterCategoryEditorViewModel editor);

    Task<bool> ConfirmAsync(ConfirmationRequest request);
}
