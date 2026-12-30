using System.ComponentModel;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>One setting of a section, as the user edits it.</summary>
public interface IGameSettingRow : INotifyPropertyChanged
{
    /// <summary>The setting's name in the API.</summary>
    string Name { get; }

    string Label { get; }

    /// <summary>What the setting does; <see langword="null"/> when its label says enough.</summary>
    string? Hint { get; }

    /// <summary>"Default: …", in the screen's language.</summary>
    string DefaultText { get; }

    /// <summary>The value to save, or <see langword="null"/> while the input is not valid.</summary>
    object? Value { get; }

    /// <summary>Whether the input differs from the saved value.</summary>
    bool IsChanged { get; }

    /// <summary>Shows the texts in the current language, keeping the input.</summary>
    void Relabel();
}
