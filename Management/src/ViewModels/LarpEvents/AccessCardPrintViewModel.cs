using System.Collections.ObjectModel;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.LarpEvents;

/// <summary>
/// The access-card print dialog: the characters shown on the events screen, all ticked, and a warning that printing
/// replaces their access codes for the event. Printing asks where to save the PDF before any code changes.
/// </summary>
public sealed class AccessCardPrintViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<AccessCardPrintViewModel, Task<bool>> _submit;

    internal AccessCardPrintViewModel(
        IManagementLocalizer localizer,
        string locale,
        IEnumerable<ParticipantListItem> participants,
        Func<AccessCardPrintViewModel, Task<bool>> submit)
        : base(localizer, locale, "events.printAccessCardsTitle")
    {
        _submit = submit;
        Characters = [.. participants.Select(participant => new AccessCardChoice(participant.CharacterId, participant.DisplayName))];
        ToggleAllCommand = new DelegateCommand(ToggleAll);
    }

    public ObservableCollection<AccessCardChoice> Characters { get; }

    public DelegateCommand ToggleAllCommand { get; }

    public string Warning => Translate("events.accessCardsWarning");

    public string ToggleAllLabel => Translate("events.toggleAllCharacters");

    public string PrintLabel => Translate("events.print");

    public IReadOnlyList<Guid> SelectedCharacterIds =>
        [.. Characters.Where(character => character.IsSelected).Select(character => character.CharacterId)];

    internal JsonElement CreateBody() =>
        JsonSerializer.SerializeToElement(new { characterIds = SelectedCharacterIds }, JsonOptions);

    private protected override async Task<bool> SubmitAsync()
    {
        if (SelectedCharacterIds.Count == 0)
        {
            ErrorMessage = Translate("errors.noCharactersSelected");
            return false;
        }

        return await _submit(this);
    }

    /// <summary>Ticks every character when any is clear; otherwise clears them all.</summary>
    private void ToggleAll()
    {
        var tick = Characters.Any(character => !character.IsSelected);
        foreach (var character in Characters)
        {
            character.IsSelected = tick;
        }
    }
}
