using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

/// <summary>Plays the user's part in each player-screen dialog through the supplied callbacks.</summary>
internal sealed class FakePlayerDialogs : IPlayerDialogService
{
    public Func<PlayerEditorViewModel, Task> OnPlayerEditor { get; init; } = _ => Task.CompletedTask;

    public Func<CharacterEditorViewModel, Task> OnCharacterEditor { get; init; } = _ => Task.CompletedTask;

    public Func<CharacterStatsViewModel, Task> OnStats { get; init; } = _ => Task.CompletedTask;

    public Func<CharacterSkillsViewModel, Task> OnCharacterSkills { get; init; } = _ => Task.CompletedTask;

    public CharacterSkillsViewModel? LastCharacterSkills { get; private set; }

    public PersonalFilesViewModel? LastPersonalFiles { get; private set; }

    public bool ConfirmResult { get; init; } = true;

    public CharacterEditorViewModel? LastCharacterEditor { get; private set; }

    public ConfirmationRequest? LastConfirmation { get; private set; }

    public Task ShowPlayerEditorAsync(PlayerEditorViewModel editor) => OnPlayerEditor(editor);

    public Task ShowCharacterEditorAsync(CharacterEditorViewModel editor)
    {
        LastCharacterEditor = editor;
        return OnCharacterEditor(editor);
    }

    public Task ShowStatsAsync(CharacterStatsViewModel stats) => OnStats(stats);

    public Task ShowCharacterSkillsAsync(CharacterSkillsViewModel skills)
    {
        LastCharacterSkills = skills;
        return OnCharacterSkills(skills);
    }

    public Task ShowPersonalFilesAsync(PersonalFilesViewModel personalFiles)
    {
        LastPersonalFiles = personalFiles;
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        return Task.FromResult(ConfirmResult);
    }

    /// <summary>Whether the save dialog is completed rather than cancelled.</summary>
    public bool ExportResult { get; init; } = true;

    /// <summary>Whether a viewer opens the previewed PDF.</summary>
    public bool PreviewResult { get; init; } = true;

    public byte[]? LastExportedPdf { get; private set; }

    public byte[]? LastPreviewedPdf { get; private set; }

    public Task<bool> ExportPdfAsync(byte[] pdf, string suggestedFileName, string fileTypeName)
    {
        LastExportedPdf = pdf;
        return Task.FromResult(ExportResult);
    }

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        LastPreviewedPdf = pdf;
        return Task.FromResult(PreviewResult);
    }
}
